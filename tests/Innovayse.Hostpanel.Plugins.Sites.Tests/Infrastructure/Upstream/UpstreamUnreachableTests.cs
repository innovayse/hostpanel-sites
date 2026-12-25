using System.Net;
using System.Net.Sockets;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary>
/// A call that gets no answer is logged with which upstream it was (the service) and why (the failure kinds), and with
/// nothing else of the request: no address, no path, no key, no message of the failure.
/// </summary>
public sealed class UpstreamUnreachableTests
{
    /// <summary>The key of a client, which must never reach the origin.</summary>
    private const string ClientKey = Calls.ClientKey;

    /// <summary>A message of the failure that must never reach the origin.</summary>
    private const string FailureMessage = "Connection refused (ai.example.test:8443) with-a-secret-in-it";

    /// <summary>The site the turn works on.</summary>
    private static readonly Guid SiteId = Guid.Parse("0b9f0d0e-6a59-4b1f-9a64-1d1f2a3b4c5d");

    /// <summary>The AI service client over a fake upstream.</summary>
    /// <param name="http">The fake upstream.</param>
    /// <returns>The client.</returns>
    private static AiSitesApi Create(FakeHttp http) =>
        new(http, new UpstreamEndpoint(new Uri("https://ai.example.test"), null, TimeSpan.FromSeconds(20)), TimeProvider.System);

    /// <summary>The key the calls carry.</summary>
    /// <returns>The key.</returns>
    private static AiApiKey Key()
    {
        AiApiKey.TryParse(ClientKey, out var key).Should().BeTrue();
        return key!;
    }

    /// <summary>Reads a conversation with the key.</summary>
    /// <param name="api">The client.</param>
    /// <returns>The read.</returns>
    private static Task<ConversationInfo?> Read(AiSitesApi api) =>
        api.GetConversationAsync(Key(), "hp1:abc", SiteId, Guid.NewGuid(), CancellationToken.None);

    /// <summary>An upstream that refuses the connection, as one that is restarting does.</summary>
    /// <param name="method">The method to refuse.</param>
    /// <param name="path">The path prefix to refuse.</param>
    /// <returns>The fake upstream.</returns>
    private static FakeHttp Refusing(HttpMethod method, string path) =>
        new FakeHttp().On(method, path, (_, _) => throw new HttpRequestException(
            HttpRequestError.ConnectionError, FailureMessage, new SocketException((int)SocketError.ConnectionRefused)));

    /// <summary>A read that cannot connect names the service and the failure kinds, never the address.</summary>
    [Fact]
    public async Task A_read_that_cannot_connect_names_the_service_and_the_reason()
    {
        var api = Create(Refusing(HttpMethod.Get, "/v1/key/sites/conversations/"));

        var failure = (await FluentActions.Awaiting(() => Read(api))
            .Should().ThrowAsync<UpstreamException>()).Which;

        failure.Code.Should().Be(UpstreamErrorCodes.Unreachable);
        failure.Status.Should().Be(0);
        failure.Origin.Should().Be("innovayse-ai (ConnectionError, ConnectionRefused)");
    }

    /// <summary>The start of a chat turn that cannot connect says the same, through the same code.</summary>
    [Fact]
    public async Task A_chat_start_that_cannot_connect_names_the_service_and_the_reason()
    {
        var api = Create(Refusing(HttpMethod.Post, "/v1/key/sites/chat"));

        var failure = (await FluentActions.Awaiting(() => api.StartChatAsync(Key(), 
                new ChatInstruction("hp1:abc", SiteId, null, "Hi", "en"), CancellationToken.None))
            .Should().ThrowAsync<UpstreamException>()).Which;

        failure.Code.Should().Be(UpstreamErrorCodes.Unreachable);
        failure.Origin.Should().Be("innovayse-ai (ConnectionError, ConnectionRefused)");
    }

    /// <summary>The origin carries no address, no key, no path and no message of the failure.</summary>
    [Fact]
    public async Task The_origin_carries_no_key_path_or_failure_message()
    {
        var api = Create(Refusing(HttpMethod.Get, "/v1/key/sites/conversations/"));

        var failure = (await FluentActions.Awaiting(() => Read(api))
            .Should().ThrowAsync<UpstreamException>()).Which;

        failure.Origin.Should().NotContain("ai.example.test").And.NotContain("8443").And.NotContain(ClientKey).And.NotContain("v1/key").And.NotContain("secret");
        failure.Message.Should().NotContain(ClientKey).And.NotContain("secret");
    }

    /// <summary>A failure without a transport error (here a status) names the service only, as before.</summary>
    [Fact]
    public async Task A_refusal_names_the_service_only()
    {
        var http = new FakeHttp().On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.ServiceUnavailable);

        var failure = (await FluentActions.Awaiting(() => Read(Create(http)))
            .Should().ThrowAsync<UpstreamException>()).Which;

        failure.Status.Should().Be(503);
        failure.Origin.Should().Be("innovayse-ai");
    }
}
