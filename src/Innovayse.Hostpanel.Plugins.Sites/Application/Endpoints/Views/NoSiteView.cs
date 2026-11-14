using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A service without a site, as the client sees it.</summary>
/// <param name="HasSite">Always false.</param>
/// <param name="Status"><see cref="SiteStatuses.None"/>, or <see cref="SiteStatuses.SettingUp"/> while the live target is still to be set.</param>
/// <param name="StatusText">The status in the reader's language.</param>
/// <param name="Nameservers">The name servers a domain is pointed at.</param>
/// <param name="SetupPending">Whether the stage target is set and the next create call sets the live one.</param>
/// <param name="Message">The sentence a form shows after it changed the site; left out of a plain read.</param>
internal sealed record NoSiteView(
    bool HasSite,
    string Status,
    string StatusText,
    IReadOnlyList<NameserverView> Nameservers,
    bool SetupPending,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Message = null);
