using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The JSON calls both upstream clients make: one named client per service, the key header, the per-call timeout, and
/// a refusal turned into an <see cref="UpstreamException"/> that carries no body.
/// </summary>
internal abstract class UpstreamClient
{
    /// <summary>JSON as both services write it: camelCase, string enums.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Creates the named clients.</summary>
    private readonly IHttpClientFactory _clients;

    /// <summary>Initializes a new instance of the <see cref="UpstreamClient"/> class.</summary>
    /// <param name="clients">Creates the named clients.</param>
    /// <param name="endpoint">The service.</param>
    protected UpstreamClient(IHttpClientFactory clients, UpstreamEndpoint endpoint)
    {
        _clients = clients;
        Endpoint = endpoint;
    }

    /// <summary>Gets the service.</summary>
    protected UpstreamEndpoint Endpoint { get; }

    /// <summary>Gets the name of the client and of the service in messages.</summary>
    protected abstract string Name { get; }

    /// <summary>Gets the header the key goes in.</summary>
    protected abstract string KeyHeader { get; }

    /// <summary>Sends a request held to the call timeout and reads the JSON answer.</summary>
    /// <typeparam name="T">The answer's shape.</typeparam>
    /// <param name="method">The method.</param>
    /// <param name="path">The path and query.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="ct">The caller's cancellation token.</param>
    /// <returns>The answer, or default for 204.</returns>
    /// <exception cref="UpstreamException">The service refused, failed or did not answer in time.</exception>
    protected async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Endpoint.Timeout);
        try
        {
            using var response = await SendRawAsync(method, path, body, HttpCompletionOption.ResponseContentRead, timeout.Token);
            await EnsureSuccessAsync(response, timeout.Token);
            return response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0
                ? default
                : await response.Content.ReadFromJsonAsync<T>(Json, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UpstreamException(Name, "TIMEOUT", 0, isTimeout: true);
        }
        catch (HttpRequestException)
        {
            throw new UpstreamException(Name, "UNREACHABLE", 0);
        }
        catch (JsonException)
        {
            throw new UpstreamException(Name, "MALFORMED_RESPONSE", 0);
        }
    }

    /// <summary>Sends a request with only the caller's token, the response left unread.</summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path and query.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="completion">When the send completes.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The response; the caller disposes it.</returns>
    protected async Task<HttpResponseMessage> SendRawAsync(
        HttpMethod method, string path, object? body, HttpCompletionOption completion, CancellationToken ct)
    {
        var client = _clients.CreateClient(Name);
        client.Timeout = Timeout.InfiniteTimeSpan;
        using var request = new HttpRequestMessage(method, Endpoint.Resolve(path));
        request.Headers.Add(KeyHeader, Endpoint.Key);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        return await client.SendAsync(request, completion, ct);
    }

    /// <summary>Turns a refusal into an <see cref="UpstreamException"/>, reading only its error code.</summary>
    /// <param name="response">The response.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task.</returns>
    /// <exception cref="UpstreamException">The status is not a success.</exception>
    protected async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw new UpstreamException(Name, await CodeOfAsync(response, ct), (int)response.StatusCode);
    }

    /// <summary>The error code of a refusal: its JSON body's <c>type</c> or <c>code</c>, else <c>HTTP_{status}</c>.</summary>
    /// <param name="response">The response.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The code.</returns>
    protected static async Task<string> CodeOfAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var fallback = $"HTTP_{(int)response.StatusCode}";
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            foreach (var name in new[] { "type", "code" })
            {
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty(name, out var value)
                    && value.ValueKind == JsonValueKind.String
                    && value.GetString() is { Length: > 0 and <= 64 } code
                    && code.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_'))
                {
                    return code;
                }
            }
        }
        catch (JsonException)
        {
            // Not JSON: the status says enough.
        }

        return fallback;
    }
}
