using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>The site of one service, for its admin panel.</summary>
/// <param name="Status">The site status, <see cref="SiteStatuses.None"/> or <see cref="SiteStatuses.Unbound"/>.</param>
/// <param name="Domain">The live domain, if any; left out when null.</param>
/// <param name="Notice">Why no site is shown, if so; left out when null.</param>
/// <param name="Versions">The latest versions; left out when null.</param>
internal sealed record AdminServiceView(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Domain,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Notice,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AdminVersionView>? Versions);
