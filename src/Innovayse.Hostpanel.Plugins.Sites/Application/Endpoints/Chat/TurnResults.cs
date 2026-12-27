using System.Globalization;
using Hostpanel.Sdk.Plugins.Ui;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;

/// <summary>
/// Writes the card closing a chat turn from the version's real state, never from the model's words: a model can say a
/// change worked when its version failed, and the check tool answers <c>ok</c> for a check that ran and did not pass.
/// </summary>
internal sealed class TurnResults
{
    /// <summary>How many versions are read to name the live one.</summary>
    private const int VersionsRead = 100;

    /// <summary>The name the site service gives a version whose check or build failed.</summary>
    private const string VersionFailed = "Failed";

    /// <summary>The characters that already end a sentence, the Armenian full stop among them.</summary>
    private const string SentenceEnds = ".!?…։:";

    /// <summary>The first letter of the Armenian alphabet.</summary>
    private const char FirstArmenianLetter = 'Ա';

    /// <summary>The last letter of the Armenian alphabet, as it is encoded.</summary>
    private const char LastArmenianLetter = 'և';

    /// <summary>The route a card's conditions read: the builder's state.</summary>
    private static readonly ChatRouteView StateRoute = new("get", RouteTemplates.SiteState);

    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="TurnResults"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="logger">Logger.</param>
    public TurnResults(ISitesApi sites, ILogger logger)
    {
        _sites = sites;
        _logger = logger;
    }

    /// <summary>Reads what a turn did.</summary>
    /// <param name="before">The site as it was when the turn started.</param>
    /// <param name="language">The reader's language.</param>
    /// <param name="charged">The credits the turn charged, as its usage report said; null when it reported none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome; a read that fails says so on the card rather than guessing.</returns>
    public async Task<TurnOutcome> ReadAsync(SiteInfo before, string language, decimal? charged, CancellationToken ct)
    {
        try
        {
            var after = await _sites.GetSiteAsync(before.Id, ct);
            if (after.LastVersionNumber == before.LastVersionNumber)
            {
                return new TurnOutcome(null, null);
            }

            var versions = (await _sites.ListVersionsAsync(before.Id, 1, VersionsRead, ct)).Items;
            return versions.FirstOrDefault(version => version.Number == after.LastVersionNumber) is { } newest
                ? Describe(after, newest, versions, language, charged)
                : Unknown(language);
        }
        catch (UpstreamException ex)
        {
            _logger.LogWarning("The result of a turn on site {SiteId} could not be read: {Code} {Status} from {Origin}", before.Id, ex.Code, ex.Status, ex.Origin);
            return Unknown(language);
        }
    }

    /// <summary>The outcome of a turn that made a version.</summary>
    /// <param name="site">The site after the turn.</param>
    /// <param name="newest">The newest version.</param>
    /// <param name="versions">The versions read, to name the live one.</param>
    /// <param name="language">The reader's language.</param>
    /// <param name="charged">The credits the turn charged, or null.</param>
    /// <returns>The outcome.</returns>
    private static TurnOutcome Describe(SiteInfo site, VersionInfo newest, IReadOnlyList<VersionInfo> versions, string language, decimal? charged)
    {
        if (newest.Status == VersionFailed)
        {
            var reasons = VersionChecks.FailedReasons(newest);
            var text = Sentences(Texts.Get(reasons[0], language), Texts.Get(TextKeys.ResultUnchanged, language), Charged(charged, language));
            return new TurnOutcome(
                new ChatResultView(
                    PluginChatEvents.ToneDanger,
                    Texts.Get(TextKeys.ResultFailedTitle, language, newest.Number),
                    text,
                    [new ChatResultActionView(Texts.Get(TextKeys.ResultRetry, language), null, null, true)],
                    Details(newest, reasons, language)),
                new ChatStepView(ChatEventMapper.StepChecking, Texts.Get(TextKeys.ToolChecksFailed, language), PluginChatEvents.StepFailed));
        }

        if (newest.ReleaseId is null || newest.ReleaseId != site.LivePreviewRelease)
        {
            return new TurnOutcome(
                new ChatResultView(
                    PluginChatEvents.ToneWarning,
                    Texts.Get(TextKeys.ResultPendingTitle, language, newest.Number),
                    Sentences(Texts.Get(TextKeys.ResultPendingText, language), Charged(charged, language)),
                    [],
                    []),
                new ChatStepView(ChatEventMapper.StepDeploying, Texts.Get(TextKeys.ToolDeployFailed, language), PluginChatEvents.StepFailed));
        }

        var live = versions.FirstOrDefault(version => version.ReleaseId is not null && version.ReleaseId == site.LiveProdRelease);
        var liveText = live is null
            ? Texts.Get(TextKeys.ResultNoLive, language)
            : Texts.Get(TextKeys.ResultStillLive, language, live.Number);
        // Each button is on offer only while the state still names this version: once it is published, undone or replaced by
        // a newer one the server would refuse the call, and the card, which stays in the conversation, must stop offering it.
        IReadOnlyList<ChatResultActionView> actions =
        [
            new(
                Texts.Get(TextKeys.StatePublish, language, newest.Number),
                new ChatRouteView("post", RouteTemplates.SitePublish),
                Texts.Get(TextKeys.ResultPublishConfirm, language),
                null,
                Ended(BuilderStateFields.PublishState),
                new ChatActionBodyView(newest.Number),
                Current(BuilderStateFields.PublishVersion, newest.Number)),
            new(
                Texts.Get(TextKeys.ResultUndo, language),
                new ChatRouteView("post", RouteTemplates.SiteUndo),
                Texts.Get(TextKeys.ResultUndoConfirm, language),
                null,
                Ended(BuilderStateFields.PreviewState),
                new ChatActionBodyView(newest.Number),
                Current(BuilderStateFields.PreviewVersion, newest.Number)),
        ];
        return new TurnOutcome(
            new ChatResultView(
                PluginChatEvents.ToneSuccess,
                Texts.Get(TextKeys.ResultReadyTitle, language, newest.Number),
                Sentences(Closed(newest.Message), liveText, Charged(charged, language)),
                actions,
                Details(newest, [], language)),
            null);
    }

    /// <summary>The outcome when the state could not be read.</summary>
    /// <param name="language">The reader's language.</param>
    /// <returns>The outcome.</returns>
    private static TurnOutcome Unknown(string language) => new(
        new ChatResultView(PluginChatEvents.ToneWarning, Texts.Get(TextKeys.ResultUnknownTitle, language), Texts.Get(TextKeys.ResultUnknownText, language), [], []),
        null);

    /// <summary>When a deployment a card's action started has ended, as the builder's state reads it.</summary>
    /// <param name="field">The state's field for that target.</param>
    /// <returns>The condition.</returns>
    private static ChatConditionView<string> Ended(string field) =>
        new(StateRoute, field, [SiteStatuses.PublishDone, SiteStatuses.PublishFailed]);

    /// <summary>While the builder's state still names a version in a field, which is what makes a card's button current.</summary>
    /// <param name="field">The state's field naming a version.</param>
    /// <param name="version">The version the card is about.</param>
    /// <returns>The condition.</returns>
    private static ChatConditionView<int> Current(string field, int version) =>
        new(StateRoute, field, [version]);

    /// <summary>The sentence of what a turn charged.</summary>
    /// <param name="charged">The credits, or null.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The sentence; null when the turn reported no charge, which is never written as zero.</returns>
    private static string? Charged(decimal? charged, string language) => charged is > 0m
        ? Texts.Get(TextKeys.ResultCharged, language, charged.Value.ToString("0.##", CultureInfo.InvariantCulture))
        : null;

    /// <summary>Joins the sentences that have a value.</summary>
    /// <param name="sentences">The sentences.</param>
    /// <returns>One paragraph.</returns>
    private static string Sentences(params string?[] sentences) => string.Join(' ', sentences.Where(sentence => !string.IsNullOrWhiteSpace(sentence)));

    /// <summary>
    /// A version's own message as a sentence. The AI writes it like a commit title, without a full stop, and the card's
    /// next sentence would run into it.
    /// </summary>
    /// <param name="message">The version's message, or null; in the language the AI wrote it in, whose full stop is used.</param>
    /// <returns>The message with an end; null or blank as it came.</returns>
    private static string? Closed(string? message)
    {
        var text = message?.TrimEnd();
        return string.IsNullOrEmpty(text) || SentenceEnds.Contains(text[^1])
            ? text
            : text + (text[^1] is >= FirstArmenianLetter and <= LastArmenianLetter ? '։' : '.');
    }

    /// <summary>The lines behind a card's details switch: how many checks passed, then what failed.</summary>
    /// <param name="version">The version.</param>
    /// <param name="reasons">The sentence keys of what failed.</param>
    /// <param name="language">The reader's language.</param>
    /// <returns>The lines.</returns>
    private static IReadOnlyList<string> Details(VersionInfo version, IReadOnlyList<string> reasons, string language) =>
        new[] { VersionChecks.Summary(version, language) }
            .Concat(reasons.Select(reason => Texts.Get(reason, language)))
            .OfType<string>()
            .ToList();
}
