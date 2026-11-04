using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fakes;

/// <summary>One request the fake upstream saw: method, path and query, headers and body.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Url">The absolute URL.</param>
/// <param name="Headers">Every request header, joined per name.</param>
/// <param name="Body">The body text, or empty.</param>
public sealed record SeenRequest(HttpMethod Method, Uri Url, IReadOnlyDictionary<string, string> Headers, string Body)
{
    /// <summary>The path and query, e.g. <c>/api/v1/sites?ownerRef=x</c>.</summary>
    public string PathAndQuery => Url.PathAndQuery;
}

/// <summary>
/// A scripted upstream: answers each request with the latest matching rule (method and path prefix), or 404, and keeps
/// every request it saw. Hands out clients through <see cref="IHttpClientFactory"/> like the host does.
/// </summary>
public sealed class FakeHttp : HttpMessageHandler, IHttpClientFactory
{
    /// <summary>The scripted answers: method, path prefix and the answer to give; the latest match wins.</summary>
    private readonly List<(HttpMethod Method, string Path, Func<SeenRequest, CancellationToken, Task<HttpResponseMessage>> Answer)> _rules = [];

    /// <summary>Every request seen, in order.</summary>
    public List<SeenRequest> Requests { get; } = [];

    /// <summary>The names clients were asked for.</summary>
    public List<string> ClientNames { get; } = [];

    /// <summary>Answers a method and path prefix with a status and a JSON body.</summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path prefix.</param>
    /// <param name="status">The status.</param>
    /// <param name="json">The body, or null for none.</param>
    /// <returns>This fake.</returns>
    public FakeHttp On(HttpMethod method, string path, HttpStatusCode status, string? json = null) =>
        On(method, path, (_, _) => Task.FromResult(Json(status, json)));

    /// <summary>Answers a method and path prefix with a function.</summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path prefix.</param>
    /// <param name="answer">Builds the answer.</param>
    /// <returns>This fake.</returns>
    public FakeHttp On(HttpMethod method, string path, Func<SeenRequest, CancellationToken, Task<HttpResponseMessage>> answer)
    {
        _rules.Insert(0, (method, path, answer));
        return this;
    }

    /// <summary>A JSON response.</summary>
    /// <param name="status">The status.</param>
    /// <param name="json">The body, or null for none.</param>
    /// <returns>The response.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, string? json) => new(status)
    {
        Content = json is null ? new ByteArrayContent([]) : new StringContent(json, Encoding.UTF8, "application/json"),
    };

    /// <inheritdoc />
    public HttpClient CreateClient(string name)
    {
        ClientNames.Add(name);
        return new HttpClient(this, disposeHandler: false);
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers.Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(pair => pair.Key, pair => string.Join(",", pair.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var seen = new SeenRequest(request.Method, request.RequestUri!, headers, body);
        Requests.Add(seen);
        foreach (var rule in _rules)
        {
            if (rule.Method == request.Method && request.RequestUri!.AbsolutePath.StartsWith(rule.Path, StringComparison.Ordinal))
            {
                return await rule.Answer(seen, cancellationToken);
            }
        }

        return Json(HttpStatusCode.NotFound, "{\"type\":\"NOT_FOUND\",\"detail\":\"no rule\"}");
    }
}
