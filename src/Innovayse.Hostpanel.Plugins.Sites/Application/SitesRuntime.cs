using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Chat;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Hosting;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Routes;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;
using Innovayse.Hostpanel.Plugins.Sites.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Sites.Application.Settings;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Application;

/// <summary>
/// What a configured plugin works with: the two upstream ports and every route object over them, built once
/// per plugin instance by the entry point, which is the only type that names the adapters behind the ports. Every member
/// holds only read-only references, so one runtime serves concurrent calls.
/// </summary>
internal sealed class SitesRuntime
{
    /// <summary>Initializes a new instance of the <see cref="SitesRuntime"/> class.</summary>
    /// <param name="settings">The checked settings.</param>
    /// <param name="sites">The site service.</param>
    /// <param name="ai">The AI service.</param>
    /// <param name="panel">The panel routes of the AI service.</param>
    /// <param name="protector">Encrypts the owner's panel key.</param>
    /// <param name="store">The plugin-wide store.</param>
    /// <param name="logger">Logger; never handed a key or a private key.</param>
    /// <param name="time">The clock.</param>
    public SitesRuntime(
        PluginSettings settings,
        ISitesApi sites,
        IAiSitesApi ai,
        IPanelApi panel,
        IPanelSecretProtector protector,
        IPluginStore store,
        ILogger logger,
        TimeProvider time)
    {
        Settings = settings;
        Sites = sites;
        Ai = ai;
        Panel = new PanelStore(store, protector, settings.OwnerPrefix, logger);
        var directory = new ClientDirectory(store, logger);
        var credits = new ClientCredits(panel, Panel, directory, logger);
        CreditRoutes = new CreditRoutes(Panel, credits, logger);
        var packs = new PackSale(Panel, logger);
        ConnectionRoutes = new ConnectionRoutes(settings, panel, sites, Panel, directory, packs, protector, time, logger);
        SellingRoutes = new SellingRoutes(Panel, logger);
        CreditFulfilment = new CreditFulfilment(panel, Panel, directory, logger);
        SiteRoutes = new SiteRoutes(settings, sites, logger);
        AdminRoutes = new AdminRoutes(sites, CreditRoutes, Panel, panel, SiteRoutes, logger);
        var frameOrigin = FrameOrigin.Of(settings.ClientPortalUrl);
        BuilderRoutes = new BuilderRoutes(sites, SiteRoutes, frameOrigin, logger);
        var selection = new SelectionResolver(sites, logger);
        ChatRoutes = new ChatRoutes(ai, Panel, credits, sites, SiteRoutes, selection, new TurnResults(sites, logger), logger);
        SelectionRoutes = new SelectionRoutes(SiteRoutes, selection);
        var framing = new PreviewFraming(sites, frameOrigin, logger);
        PreviewRoutes = new PreviewRoutes(sites, SiteRoutes, framing, logger);
        SiteAdminRoutes = new SiteAdminRoutes(sites, SiteRoutes, framing, frameOrigin, logger);
        SiteCreation = new SiteCreation(sites, SiteRoutes, Panel, logger, time);
    }

    /// <summary>Gets the checked settings.</summary>
    public PluginSettings Settings { get; }

    /// <summary>Gets the site service.</summary>
    public ISitesApi Sites { get; }

    /// <summary>Gets the AI service.</summary>
    public IAiSitesApi Ai { get; }

    /// <summary>Gets the routes that read and publish a site.</summary>
    public SiteRoutes SiteRoutes { get; }

    /// <summary>Gets the dashboard card and the admin pages.</summary>
    public AdminRoutes AdminRoutes { get; }

    /// <summary>Gets the plugin-wide records.</summary>
    public PanelStore Panel { get; }

    /// <summary>Gets the route of the client's credits.</summary>
    public CreditRoutes CreditRoutes { get; }

    /// <summary>Gets the routes of the owner's connection.</summary>
    public ConnectionRoutes ConnectionRoutes { get; }

    /// <summary>Gets the routes of the owner's selling settings.</summary>
    public SellingRoutes SellingRoutes { get; }

    /// <summary>Gets what delivers paid credit packs.</summary>
    public CreditFulfilment CreditFulfilment { get; }

    /// <summary>Gets the builder state and undo routes.</summary>
    public BuilderRoutes BuilderRoutes { get; }

    /// <summary>Gets the chat routes.</summary>
    public ChatRoutes ChatRoutes { get; }

    /// <summary>Gets the preview link route.</summary>
    public PreviewRoutes PreviewRoutes { get; }

    /// <summary>Gets the route that opens the live site's admin.</summary>
    public SiteAdminRoutes SiteAdminRoutes { get; }

    /// <summary>Gets the lookup behind the preview's selection chips.</summary>
    public SelectionRoutes SelectionRoutes { get; }

    /// <summary>Gets the site creation.</summary>
    public SiteCreation SiteCreation { get; }
}
