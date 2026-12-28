using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;

/// <summary>
/// Allows the client portal to frame a site's private preview, which refuses every other origin. Both frames of the preview,
/// the site and its admin, need it before their link is issued.
/// </summary>
internal sealed class PreviewFraming
{
    /// <summary>The site service.</summary>
    private readonly ISitesApi _sites;

    /// <summary>The client portal's origin, the one that may frame the preview, or null when the host names no https portal.</summary>
    private readonly string? _frameOrigin;

    /// <summary>Logger; handed ids and codes only.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PreviewFraming"/> class.</summary>
    /// <param name="sites">The site service.</param>
    /// <param name="frameOrigin">The client portal's origin (see <see cref="FrameOrigin"/>), or null to leave the site service's value as it is.</param>
    /// <param name="logger">Logger.</param>
    public PreviewFraming(ISitesApi sites, string? frameOrigin, ILogger logger)
    {
        _sites = sites;
        _frameOrigin = frameOrigin;
        _logger = logger;
    }

    /// <summary>
    /// Makes the client portal the origin allowed to frame the site's preview, when the host names one and the site carries
    /// another (or none). Nothing is sent when they already match.
    /// </summary>
    /// <param name="route">The route context.</param>
    /// <param name="site">The client's own site.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>False when the site service failed to take the origin; the failure is logged by its code and status only.</returns>
    public async Task<bool> AllowAsync(RouteContext route, SiteInfo site, CancellationToken ct)
    {
        if (_frameOrigin is null || string.Equals(site.PreviewFrameOrigin, _frameOrigin, StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            await _sites.SetPreviewFrameOriginAsync(site.Id, _frameOrigin, ct);
            return true;
        }
        catch (UpstreamException ex) when (ex.Code != UpstreamCodes.LaunchAccessForbidden)
        {
            _logger.LogWarning("The preview frame origin of service {ServiceId} could not be set: {Code} {Status} from {Origin}", route.ServiceId, ex.Code, ex.Status, ex.Origin);
            return false;
        }
    }
}
