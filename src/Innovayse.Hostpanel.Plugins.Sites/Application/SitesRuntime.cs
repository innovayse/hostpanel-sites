using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;
using Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application;

/// <summary>
/// What a configured plugin works with: the two upstream ports and every route and fulfilment object over them, built once
/// per plugin instance by the entry point, which is the only type that names the adapters behind the ports. Every member
/// holds only read-only references, so one runtime serves concurrent calls.
/// </summary>
internal sealed class SitesRuntime
{
    /// <summary>Initializes a new instance of the <see cref="SitesRuntime"/> class.</summary>
    /// <param name="settings">The checked settings.</param>
    /// <param name="sites">The site service.</param>
    /// <param name="ai">The AI service.</param>
    /// <param name="logger">Logger; never handed a key or a private key.</param>
    /// <param name="time">The clock.</param>
    public SitesRuntime(PluginSettings settings, ISitesApi sites, IAiSitesApi ai, ILogger logger, TimeProvider time)
    {
        Settings = settings;
        Sites = sites;
        Ai = ai;
        Credits = new CreditFulfilment(settings, ai, logger);
        SiteRoutes = new SiteRoutes(settings, sites, ai, logger);
        AdminRoutes = new AdminRoutes(settings, sites, ai, SiteRoutes, logger);
        BuilderRoutes = new BuilderRoutes(settings, sites, ai, SiteRoutes, logger);
        var selection = new SelectionResolver(sites, logger);
        ChatRoutes = new ChatRoutes(settings, ai, sites, SiteRoutes, selection, new TurnResults(sites, logger), logger);
        SelectionRoutes = new SelectionRoutes(SiteRoutes, selection);
        PreviewRoutes = new PreviewRoutes(sites, SiteRoutes, FrameOrigin.Of(settings.ClientPortalUrl), logger);
        SiteCreation = new SiteCreation(sites, SiteRoutes, logger, time);
    }

    /// <summary>Gets the checked settings.</summary>
    public PluginSettings Settings { get; }

    /// <summary>Gets the site service.</summary>
    public ISitesApi Sites { get; }

    /// <summary>Gets the AI service.</summary>
    public IAiSitesApi Ai { get; }

    /// <summary>Gets the AI credits side of the fulfilment hooks.</summary>
    public CreditFulfilment Credits { get; }

    /// <summary>Gets the routes that read and publish a site.</summary>
    public SiteRoutes SiteRoutes { get; }

    /// <summary>Gets the dashboard card and the admin pages.</summary>
    public AdminRoutes AdminRoutes { get; }

    /// <summary>Gets the builder state and undo routes.</summary>
    public BuilderRoutes BuilderRoutes { get; }

    /// <summary>Gets the chat routes.</summary>
    public ChatRoutes ChatRoutes { get; }

    /// <summary>Gets the preview link route.</summary>
    public PreviewRoutes PreviewRoutes { get; }

    /// <summary>Gets the lookup behind the preview's selection chips.</summary>
    public SelectionRoutes SelectionRoutes { get; }

    /// <summary>Gets the site creation.</summary>
    public SiteCreation SiteCreation { get; }
}
