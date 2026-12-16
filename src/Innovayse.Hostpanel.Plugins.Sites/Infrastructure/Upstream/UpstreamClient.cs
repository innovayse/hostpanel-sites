using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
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

    /// <summary>The longest error code taken from a refusal body, in characters; a longer one is not trusted.</summary>
    private const int MaxCodeLength = 64;

    /// <summary>The members of a refusal body read for its code, in order: the problem <c>type</c>, then <c>code</c>.</summary>
    private static readonly string[] CodeMembers = ["type", "code"];

    /// <summary>Creates the named clients.</summary>
    private readonly IHttpClientFactory _clients;

    /// <summary>Initializes a new instance of the <see cref="UpstreamClient"/> class.</summary>
    /// <param name="clients">Creates the named client of the service.</param>
    /// <param name="endpoint">Where the service is, its key and the call time limit.</param>
    protected UpstreamClient(IHttpClientFactory clients, UpstreamEndpoint endpoint)
    {
        _clients = clients;
        Endpoint = endpoint;
    }

    /// <summary>Gets where the service is, its key and the call time limit.</summary>
    protected UpstreamEndpoint Endpoint { get; }

    /// <summary>Gets the name of the client and of the service in messages.</summary>
    protected abstract string Name { get; }

    /// <summary>Gets the header the key goes in.</summary>
    protected abstract string KeyHeader { get; }

    /// <summary>Sends a request held to the call timeout and reads the JSON answer, which must be present.</summary>
    /// <typeparam name="T">The answer's shape.</typeparam>
    /// <param name="method">The method.</param>
    /// <param name="path">The path and query, relative to the base address.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="ct">The caller's cancellation token.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="UpstreamException">
    /// The service refused, failed, did not answer in time, answered too much, or answered no body.
    /// </exception>
    protected async Task<T> SendForAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
        where T : class
    {
        // A missing answer is a broken contract, refused here rather than surfacing later as a null dereference.
        return await SendAsync<T>(method, path, body, ct)
            ?? throw new UpstreamException(Name, UpstreamErrorCodes.MalformedResponse, 0);
    }

    /// <summary>Sends a request held to the call timeout and reads the JSON answer, if any.</summary>
    /// <typeparam name="T">The answer's shape.</typeparam>
    /// <param name="method">The method.</param>
    /// <param name="path">The path and query, relative to the base address.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="ct">The caller's cancellation token.</param>
    /// <returns>The answer, or default for an empty body.</returns>
    /// <exception cref="UpstreamException">The service refused, failed, did not answer in time or answered too much.</exception>
    protected async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Endpoint.Timeout);
        try
        {
            // Headers only: the body is read below through the bounded reader, never buffered whole by the client.
            using var response = await SendRawAsync(
                method, path, body, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            await EnsureSuccessAsync(response, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return default;
            }

            var bytes = await ReadBoundedAsync(response.Content, UpstreamLimits.MaxResponseBytes, timeout.Token)
                ?? throw new UpstreamException(Name, UpstreamErrorCodes.ResponseTooLarge, 0);
            return bytes.Length == 0 ? default : JsonSerializer.Deserialize<T>(bytes, Json);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UpstreamException(Name, UpstreamErrorCodes.Timeout, 0, isTimeout: true);
        }
        catch (HttpRequestException ex)
        {
            throw Unreachable(ex);
        }
        catch (JsonException)
        {
            throw new UpstreamException(Name, UpstreamErrorCodes.MalformedResponse, 0);
        }
    }

    /// <summary>
    /// Sends a ready body (e.g. a multipart form) held to its own time limit, not the call timeout, and reads the JSON
    /// answer, which must be present.
    /// </summary>
    /// <typeparam name="T">The answer's shape.</typeparam>
    /// <param name="path">The path, relative to the base address.</param>
    /// <param name="content">The body; the caller disposes it.</param>
    /// <param name="limit">How long the call may take.</param>
    /// <param name="ct">The caller's cancellation token.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="UpstreamException">The service refused, failed, did not answer in time or answered badly.</exception>
    protected async Task<T> PostContentForAsync<T>(string path, HttpContent content, TimeSpan limit, CancellationToken ct)
        where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(limit);
        try
        {
            var client = _clients.CreateClient(Name);
            client.Timeout = Timeout.InfiniteTimeSpan;
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint.Resolve(path)) { Content = content };
            Authenticate(request, path);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            await EnsureSuccessAsync(response, timeout.Token);
            var bytes = await ReadBoundedAsync(response.Content, UpstreamLimits.MaxResponseBytes, timeout.Token)
                ?? throw new UpstreamException(Name, UpstreamErrorCodes.ResponseTooLarge, 0);
            return (bytes.Length == 0 ? null : JsonSerializer.Deserialize<T>(bytes, Json))
                ?? throw new UpstreamException(Name, UpstreamErrorCodes.MalformedResponse, 0);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UpstreamException(Name, UpstreamErrorCodes.Timeout, 0, isTimeout: true);
        }
        catch (HttpRequestException ex)
        {
            throw Unreachable(ex);
        }
        catch (JsonException)
        {
            throw new UpstreamException(Name, UpstreamErrorCodes.MalformedResponse, 0);
        }
    }

    /// <summary>Sends a request with the service key, the response left unread.</summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path and query, relative to the base address.</param>
    /// <param name="body">The body, or null.</param>
    /// <param name="completion">When the send completes.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The response; the caller disposes it.</returns>
    protected async Task<HttpResponseMessage> SendRawAsync(
        HttpMethod method, string path, object? body, HttpCompletionOption completion, CancellationToken ct)
    {
        var client = _clients.CreateClient(Name);

        // The limits are the callers' tokens: a client timeout would also cut a chat stream that is still talking.
        client.Timeout = Timeout.InfiniteTimeSpan;
        using var request = new HttpRequestMessage(method, Endpoint.Resolve(path));
        Authenticate(request, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        return await client.SendAsync(request, completion, ct);
    }

    /// <summary>
    /// The failure of a call that got no answer, naming the kind of failure (the transport error and,
    /// below it, the socket error, e.g. <c>ConnectionError, ConnectionRefused</c>), so the log says why the upstream could not
    /// be reached. Only names of kinds are taken, never an address, a message, a path or a key.
    /// </summary>
    /// <param name="failure">The transport failure.</param>
    /// <returns>The exception to throw.</returns>
    protected UpstreamException Unreachable(HttpRequestException failure)
    {
        var reason = failure.InnerException is SocketException socket
            ? $"{failure.HttpRequestError}, {socket.SocketErrorCode}"
            : failure.HttpRequestError.ToString();
        return new UpstreamException(Name, UpstreamErrorCodes.Unreachable, 0, reason: reason);
    }

    /// <summary>Puts the service's credential on a request: by default its service key in <see cref="KeyHeader"/>.</summary>
    /// <param name="request">The request being built.</param>
    /// <param name="path">The path and query, relative to the base address, which a client may route a credential by.</param>
    protected virtual void Authenticate(HttpRequestMessage request, string path)
    {
        request.Headers.Add(KeyHeader, Endpoint.Key);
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

    /// <summary>
    /// The error code of a refusal: its JSON body's <c>type</c> or <c>code</c> when it is SCREAMING_SNAKE, else
    /// <c>HTTP_{status}</c>. At most <see cref="UpstreamLimits.MaxErrorBodyBytes"/> are read; a larger body is ignored.
    /// </summary>
    /// <param name="response">The response.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The code.</returns>
    protected static async Task<string> CodeOfAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var fallback = string.Create(
            CultureInfo.InvariantCulture, $"{UpstreamErrorCodes.HttpStatusPrefix}{(int)response.StatusCode}");
        var bytes = await ReadBoundedAsync(response.Content, UpstreamLimits.MaxErrorBodyBytes, ct);
        if (bytes is not { Length: > 0 })
        {
            return fallback;
        }

        try
        {
            using var document = JsonDocument.Parse(bytes);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return fallback;
            }

            foreach (var name in CodeMembers)
            {
                if (document.RootElement.TryGetProperty(name, out var value)
                    && value.ValueKind == JsonValueKind.String
                    && value.GetString() is { Length: > 0 and <= MaxCodeLength } code
                    && code.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_'))
                {
                    return UpstreamVocabulary.Code(code);
                }
            }
        }
        catch (JsonException)
        {
            // Not JSON: the status says enough.
        }

        return fallback;
    }

    /// <summary>
    /// Reads a body up to a limit: refused at once when it declares a larger length, and stopped one byte past the
    /// limit when it does not, so the memory held is never more than the limit plus one read.
    /// </summary>
    /// <param name="content">The body.</param>
    /// <param name="maxBytes">The most bytes accepted.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The bytes, or null when the body is larger than <paramref name="maxBytes"/>.</returns>
    private static async Task<byte[]?> ReadBoundedAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        if (content.Headers.ContentLength > maxBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[UpstreamLimits.ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
