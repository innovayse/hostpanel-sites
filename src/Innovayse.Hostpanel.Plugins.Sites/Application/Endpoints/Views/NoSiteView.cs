using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Views;

/// <summary>A service without a site, as the client sees it.</summary>
/// <param name="HasSite">Always false.</param>
/// <param name="Status"><see cref="SiteStatuses.None"/>, or <see cref="SiteStatuses.SettingUp"/> while the creation is begun and not finished.</param>
/// <param name="StatusText">The status in the reader's language.</param>
/// <param name="Nameservers">The name servers a domain is pointed at.</param>
/// <param name="SetupPending">Whether the creation is begun and the next create call goes on with it.</param>
/// <param name="FinishLabel">The finish button's text with the step it goes on from, or null when no creation is pending.</param>
/// <param name="Message">The sentence a create call that has steps left answers with; left out of a plain read.</param>
internal sealed record NoSiteView(
    bool HasSite,
    string Status,
    string StatusText,
    IReadOnlyList<NameserverView> Nameservers,
    bool SetupPending,
    string? FinishLabel = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Message = null);
