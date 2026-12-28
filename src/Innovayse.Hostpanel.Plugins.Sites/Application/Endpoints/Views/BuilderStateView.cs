namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>What the top of the builder and the service tab read.</summary>
/// <param name="Headline">The site, its live version and the version ready to publish, on one line.</param>
/// <param name="CanPublish">Whether the version on the preview differs from the live one.</param>
/// <param name="CanPreview">Whether the private preview can be opened: a version is on it and the site has a preview address.</param>
/// <param name="PublishState">The latest publish: <c>none</c>, <c>running</c>, <c>done</c> or <c>failed</c>.</param>
/// <param name="BuilderPath">The panel path of the builder page of this service, or null on a service no site is built on.</param>
/// <param name="Name">The site's name, or null without a site.</param>
/// <param name="Domain">The live domain, or null.</param>
/// <param name="LiveText">Which version is live, or that none is, or that there is no site.</param>
/// <param name="PublishLabel">The publish button's text with the version it publishes, or null when there is none.</param>
/// <param name="PreviewNotes">The sentence over the frame of the live site and of either admin, by the preview block's source id.</param>
/// <param name="PreviewState">The latest deployment to the preview, in the words of <paramref name="PublishState"/>.</param>
/// <param name="PublishVersion">The version on the publish button's label, which the button sends back; null when there is none.</param>
/// <param name="PreviewVersion">The version on the preview now, which a card's Undo is about; null when there is none.</param>
/// <param name="PreviewRelease">
/// The release on the preview now, which the preview block's selection names and the chat route checks a selection against;
/// null when there is none.
/// </param>
/// <param name="CanRedeploy">Whether a version is live, which the owner can deploy again (the same release, a fresh deploy).</param>
/// <param name="RedeployLabel">The redeploy button's text with the live version, or null when nothing is live.</param>
/// <param name="RedeployVersion">The live version on the redeploy button's label, which the button sends back; null when nothing is live.</param>
/// <param name="CanFrameAdmin">Whether the live site's admin can be shown inside the builder: a version is live and the host names an https portal.</param>
/// <param name="CanFramePreviewAdmin">
/// Whether the private preview's admin can be shown inside the builder: a version is on the preview, the site has a preview
/// address and the host names an https portal.
/// </param>
internal sealed record BuilderStateView(
    string Headline,
    bool CanPublish,
    bool CanPreview,
    string PublishState,
    string? BuilderPath,
    string? Name,
    string? Domain,
    string LiveText,
    string? PublishLabel,
    IReadOnlyDictionary<string, string> PreviewNotes,
    string PreviewState,
    int? PublishVersion,
    int? PreviewVersion = null,
    string? PreviewRelease = null,
    bool CanRedeploy = false,
    string? RedeployLabel = null,
    int? RedeployVersion = null,
    bool CanFrameAdmin = false,
    bool CanFramePreviewAdmin = false);
