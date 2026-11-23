using System.Net;
using System.Text;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary>
/// The operator's AI key: with one set, the AI service client sends the chat and the conversation reads to the key
/// routes with <c>X-AI-Key</c> and no service key; every other call, and every call without a key, keeps the service key
/// and the internal routes.
/// </summary>
public sealed class AiKeyHeaderTests
{
    /// <summary>The service key of the client.</summary>
    private const string ServiceKey = "sk-SERVICE-SECRET";

    /// <summary>The header the AI key travels in.</summary>
    private const string Header = "X-AI-Key";

    /// <summary>The credits an AI service answers, JSON.</summary>
    private const string CreditsJson = "{\"balance\":0,\"held\":0,\"available\":0,\"paused\":false}";

    /// <summary>A conversation as the AI service answers it, JSON.</summary>
    private const string ConversationJson = "{\"id\":\"11111111-1111-1111-1111-111111111111\",\"running\":false,\"turnStartedAt\":null,\"messages\":[]}";

    /// <summary>The conversation the reads ask for.</summary>
    private static readonly Guid ConversationId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>The site the turns work on.</summary>
    private static readonly Guid SiteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");

    /// <summary>The AI service client over a fake upstream.</summary>
    /// <param name="http">The fake upstream.</param>
    /// <param name="aiKey">The AI key, or null for none.</param>
    /// <returns>The client.</returns>
    private static AiSitesApi Create(FakeHttp http, string? aiKey) =>
        new(http, new UpstreamEndpoint(new Uri("https://ai.example.test"), ServiceKey, TimeSpan.FromSeconds(20), aiKey), TimeProvider.System);

    /// <summary>A chat stream that ends at once.</summary>
    /// <returns>The response.</returns>
    private static HttpResponseMessage EmptyStream()
    {
        var content = new StringContent("event: done\ndata: {}\n\n", Encoding.UTF8);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>With a key the chat goes to the key route with the AI key and no service key.</summary>
    [Fact]
    public async Task With_a_key_the_chat_goes_to_the_key_route_with_the_ai_key_and_no_service_key()
    {
        var http = new FakeHttp().On(HttpMethod.Post, "/v1/key/sites/chat", (_, _) => Task.FromResult(EmptyStream()));

        var turn = await Create(http, PluginSettingsTests.CreditsAiKey)
            .StartChatAsync(new ChatInstruction("hp1:abc", SiteId, null, "Hi", "en"), CancellationToken.None);

        turn.Failure.Should().BeNull();
        var request = http.Requests.Should().ContainSingle().Which;
        request.Headers[Header].Should().Be(PluginSettingsTests.CreditsAiKey);
        request.Headers.Should().NotContainKey("X-Service-Key");
    }

    /// <summary>With a key a conversation is read from the key route with the AI key and no service key.</summary>
    [Fact]
    public async Task With_a_key_a_conversation_is_read_from_the_key_route()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.OK, ConversationJson);

        await Create(http, PluginSettingsTests.CreditsAiKey).GetConversationAsync("hp1:abc", SiteId, ConversationId, CancellationToken.None);

        var request = http.Requests.Should().ContainSingle().Which;
        request.PathAndQuery.Should().Be($"/v1/key/sites/conversations/{ConversationId}?ownerRef=hp1%3Aabc&siteId={SiteId}");
        request.Headers[Header].Should().Be(PluginSettingsTests.CreditsAiKey);
        request.Headers.Should().NotContainKey("X-Service-Key");
    }

    /// <summary>With a key every other call still goes to the internal route with the service key and never carries the AI key.</summary>
    [Fact]
    public async Task With_a_key_every_other_call_keeps_the_service_key()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/internal/sites/credits/", HttpStatusCode.OK, CreditsJson);

        await Create(http, PluginSettingsTests.CreditsAiKey).GetCreditsAsync("hp1:abc", CancellationToken.None);

        var request = http.Requests.Should().ContainSingle().Which;
        request.Headers["X-Service-Key"].Should().Be(ServiceKey);
        request.Headers.Should().NotContainKey(Header);
    }

    /// <summary>Without a key the chat and the conversation reads are the internal ones with the service key, as before.</summary>
    [Fact]
    public async Task Without_a_key_the_chat_and_conversations_are_the_internal_routes()
    {
        var http = new FakeHttp()
            .On(HttpMethod.Post, "/internal/sites/chat", (_, _) => Task.FromResult(EmptyStream()))
            .On(HttpMethod.Get, "/internal/sites/conversations/", HttpStatusCode.OK, ConversationJson);
        var api = Create(http, null);

        await api.StartChatAsync(new ChatInstruction("hp1:abc", SiteId, null, "Hi", "en"), CancellationToken.None);
        await api.GetConversationAsync("hp1:abc", SiteId, ConversationId, CancellationToken.None);

        http.Requests.Should().HaveCount(2).And.OnlyContain(request =>
            request.Headers["X-Service-Key"] == ServiceKey && !request.Headers.ContainsKey(Header));
        http.Requests.Select(request => request.Url.AbsolutePath).Should().OnlyContain(path => path.StartsWith("/internal/sites/", StringComparison.Ordinal));
    }

    /// <summary>The endpoint never prints either key.</summary>
    [Fact]
    public void The_endpoint_never_prints_either_key()
    {
        var endpoint = new UpstreamEndpoint(new Uri("https://ai.example.test"), ServiceKey, TimeSpan.FromSeconds(20), PluginSettingsTests.CreditsAiKey);

        endpoint.ToString().Should().NotContain(PluginSettingsTests.CreditsAiKey).And.NotContain(ServiceKey);
    }
}
