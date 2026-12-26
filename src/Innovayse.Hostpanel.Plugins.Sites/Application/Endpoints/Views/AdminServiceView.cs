using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The site of one service, for its admin panel.</summary>
/// <param name="Status">The site status the site service reports, or <see cref="SiteStatuses.None"/> for a service without a site.</param>
/// <param name="Domain">The live domain, if any; left out when null.</param>
/// <param name="Versions">The latest versions; left out when null.</param>
/// <param name="LaunchRefused">Whether the site service refused to create the site because the client is not on its launch allow-list.</param>
internal sealed record AdminServiceView(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Domain,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AdminVersionView>? Versions,
    bool LaunchRefused = false);
