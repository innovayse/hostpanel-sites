namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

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
