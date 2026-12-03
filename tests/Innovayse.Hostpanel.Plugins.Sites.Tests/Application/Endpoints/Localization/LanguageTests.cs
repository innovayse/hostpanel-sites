using System.Net;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints.Localization;

/// <summary>
/// The routes answer in the caller's language, one of the host's three (en, ru, hy), and in English for any other;
/// the chat asks the AI service to answer in that language too.
/// </summary>
public sealed class LanguageTests
{
    /// <summary>A client world whose live service already has a ready site.</summary>
    /// <returns>The prepared world.</returns>
    private static Calls WithSite()
    {
        var world = new Calls();
        world.Store.Values["site:10"] = JsonSerializer.Serialize(new { siteId = Calls.SiteId, state = "Ready", createdAt = DateTimeOffset.UnixEpoch });
        world.Http.On(HttpMethod.Get, $"/api/v1/sites/{Calls.SiteId}", HttpStatusCode.OK, world.SiteJson());
        return world;
    }

    /// <summary>The same reads and refusals answer in each language, and in English for one the host does not speak.</summary>
    /// <param name="language">The caller's language.</param>
    /// <param name="noSite">The status of a service without a site.</param>
    /// <param name="badSlug">A fragment of the bad address name sentence.</param>
    [Theory]
    [InlineData("en", "Not created yet", "lowercase letters")]
    [InlineData("ru", "Ещё не создан", "строчных букв")]
    [InlineData("hy", "Դեռ ստեղծված չէ", "փոքրատառ")]
    [InlineData("de", "Not created yet", "lowercase letters")]
    public async Task Routes_answer_in_the_callers_language(string language, string noSite, string badSlug)
    {
        var world = new Calls();

        var site = Calls.Json(await world.ClientAsync(HostRoutes.SiteGet, language: language));
        var refused = Calls.Problem(await world.ClientAsync(HostRoutes.SiteCreate, new { name = "Bakery", slug = "-" }, language: language), HttpStatusCode.BadRequest);

        site.GetProperty("statusText").GetString().Should().Be(noSite);
        refused.Should().Contain(badSlug);
    }

    /// <summary>A site's status is shown in the caller's language.</summary>
    /// <param name="language">The caller's language.</param>
    /// <param name="active">The active status.</param>
    [Theory]
    [InlineData("en", "Active")]
    [InlineData("ru", "Активен")]
    [InlineData("hy", "Ակտիվ")]
    public async Task A_site_status_is_in_the_callers_language(string language, string active)
    {
        var site = Calls.Json(await WithSite().ClientAsync(HostRoutes.SiteGet, language: language));

        site.GetProperty("statusText").GetString().Should().Be(active);
    }

    /// <summary>The chat tells the AI service the caller's language, so the assistant answers in it.</summary>
    /// <param name="language">The caller's language.</param>
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("hy")]
    public async Task The_chat_passes_the_callers_language_to_the_ai(string language)
    {
        var world = WithSite();
        world.Http.On(HttpMethod.Post, "/internal/sites/chat", (_, _) =>
        {
            var content = new StringContent("event: done\ndata: {}\n\n", Encoding.UTF8);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        var reply = await world.ClientAsync(HostRoutes.ChatSend, new { message = "Hello" }, language: language);
        await foreach (var _ in reply.Events!)
        {
        }

        var sent = JsonDocument.Parse(world.Http.Requests.Single(r => r.Url.AbsolutePath == "/internal/sites/chat").Body).RootElement;
        sent.GetProperty("locale").GetString().Should().Be(language);
    }

    /// <summary>
    /// Every sentence the plugin answers with has its own text in each of the three languages: none empty, and the
    /// Russian and Armenian ones written in their own script, not left in English.
    /// </summary>
    [Fact]
    public void Every_sentence_is_written_in_all_three_languages()
    {
        foreach (var key in Texts.Keys)
        {
            var english = Texts.Get(key, "en");
            var russian = Texts.Get(key, "ru");
            var armenian = Texts.Get(key, "hy");

            english.Should().NotBeNullOrWhiteSpace(key);
            russian.Should().MatchRegex(@"\p{IsCyrillic}", key);
            armenian.Should().MatchRegex(@"\p{IsArmenian}", key);
        }
    }

    /// <summary>The admin overview's status word, product purposes and start credits are in the caller's language, and in English for one the host does not speak.</summary>
    /// <param name="language">The admin's language.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("hy")]
    [InlineData("de")]
    public async Task The_admin_overview_is_in_the_callers_language(string language)
    {
        var world = new Calls();
        world.Http
            .On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{}")
            .On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, "{\"balance\":0,\"held\":0,\"available\":0,\"paused\":false}");

        var overview = Calls.Json(await world.Plugin().HandleAsync(world.Call(HostRoutes.AdminOverview, null, null, language), CancellationToken.None));

        overview.GetProperty("status").GetString().Should().Be(Texts.Get(TextKeys.AdminStatusConnected, language));
        var first = overview.GetProperty("products").EnumerateArray().First();
        first.GetProperty("purpose").GetString().Should().Be(Texts.Get(TextKeys.AdminPurposeCredits, language));
        first.GetProperty("startCredits").GetString().Should().Be(Texts.Get(TextKeys.AdminStartCreditsNone, language));
    }
}
