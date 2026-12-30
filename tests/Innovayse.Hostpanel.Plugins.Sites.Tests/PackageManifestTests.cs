using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Slots;
using Hostpanel.Sdk.Plugins.Ui;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Localization;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests;

/// <summary>
/// The package's manifest, locales and views, read as the host reads them and held to the host's rules
/// (<c>PluginManifestValidator</c>): the <c>api.client</c> and <c>api.admin</c> routes are exactly the ones the plugin
/// dispatches (<see cref="HostRoutes"/>), views name those routes by method and path (<see cref="PluginViewRoute"/>), slots
/// and block kinds are the SDK's, every label key exists in the three locales, and nothing names a key value.
/// </summary>
public sealed partial class PackageManifestTests
{
    /// <summary>The largest view document the host reads, in bytes (256 KiB).</summary>
    private const int MaxViewBytes = 256 * 1024;

    /// <summary>The host reads manifests and views case-insensitively with camelCase string enums.</summary>
    private static readonly JsonSerializerOptions HostOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// The client permission names the host accepts on a client declaration (its <c>ClientPermission</c> flags), besides
    /// <see cref="PluginPermissions.Any"/>.
    /// </summary>
    private static readonly string[] ClientPermissions =
    [
        "ModifyMasterProfile", "ViewManageContacts", "ViewProductsServices", "ViewModifyPasswords",
        "AllowSingleSignOn", "ViewDomains", "ManageDomainSettings", "ViewPayInvoices", "ViewAcceptQuotes",
        "ViewOpenSupportTickets", "ViewManageAffiliate", "ViewEmails", "PlaceNewOrders",
    ];

    /// <summary>The three languages the package ships.</summary>
    private static readonly string[] Languages = ["en", "ru", "hy"];

    /// <summary>The package folder, found from the test's build output.</summary>
    private static string PackageFolder
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "package")))
            {
                directory = directory.Parent;
            }

            return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("No package folder found."), "package");
        }
    }

    /// <summary>A declared route with the panel it is declared for, as the host matches calls against it.</summary>
    /// <param name="Area">The panel: <c>api.client</c> or <c>api.admin</c>.</param>
    /// <param name="Route">The declaration.</param>
    private sealed record DeclaredRoute(PluginArea Area, PluginRoute Route);

    /// <summary>A label found in the manifest or a view.</summary>
    /// <param name="Property">The member that holds it, one of <see cref="PluginViews.LabelProperties"/>.</param>
    /// <param name="Key">The locale key it names.</param>
    private sealed record Label(string Property, string Key);

    /// <summary>A view file with the panel that shows it.</summary>
    /// <param name="Path">The view's path inside the package.</param>
    /// <param name="Area">The panel of the page or slot that shows it; route references resolve in this area.</param>
    private sealed record ShownView(string Path, PluginArea Area);

    /// <summary>Reads <c>plugin.json</c> as the host does.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Manifest() =>
        JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(Path.Combine(PackageFolder, "plugin.json")), HostOptions)!;

    /// <summary>Reads one locale from the manifest's inline <c>locales</c>, the only place the host reads texts from.</summary>
    /// <param name="language">The language code, <c>en</c>, <c>ru</c> or <c>hy</c>.</param>
    /// <returns>The locale's keys and texts.</returns>
    private static IReadOnlyDictionary<string, string> Locale(string language) => Manifest().Locales[language];

    /// <summary>Every view the manifest shows, with the panel that shows it.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>One entry per page or slot widget.</returns>
    private static IEnumerable<ShownView> ShownViews(PluginManifest manifest) =>
        manifest.Ui.Slots.Select(slot => new ShownView(slot.View, PluginSlots.Find(slot.Slot)!.Area))
            .Concat(manifest.Ui.Client.Pages.Select(page => new ShownView(page.View, PluginArea.Client)))
            .Concat(manifest.Ui.Admin.Pages.Select(page => new ShownView(page.View, PluginArea.Admin)));

    /// <summary>The distinct view files the manifest names.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>Paths inside the package.</returns>
    private static IEnumerable<string> ViewFiles(PluginManifest manifest) =>
        ShownViews(manifest).Select(view => view.Path).Distinct(StringComparer.Ordinal);

    /// <summary>Every block of a view: any object, at any depth, that has a <c>kind</c> member.</summary>
    /// <param name="element">The element to walk.</param>
    /// <returns>The blocks, outermost first.</returns>
    private static IEnumerable<JsonElement> Blocks(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("kind", out _))
            {
                yield return element;
            }

            foreach (var property in element.EnumerateObject())
            {
                foreach (var nested in Blocks(property.Value))
                {
                    yield return nested;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in Blocks(item))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Every value, at any depth, of a member with one of the given names.</summary>
    /// <param name="element">The element to walk.</param>
    /// <param name="names">The member names, compared exactly.</param>
    /// <returns>The member name and value of each match.</returns>
    private static IEnumerable<JsonProperty> Members(JsonElement element, IReadOnlyList<string> names)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (names.Contains(property.Name, StringComparer.Ordinal))
                {
                    yield return property;
                }

                foreach (var nested in Members(property.Value, names))
                {
                    yield return nested;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in Members(item, names))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Every label of an element: a string held by a member named in <see cref="PluginViews.LabelProperties"/>.</summary>
    /// <param name="element">The element to walk.</param>
    /// <returns>The labels.</returns>
    private static IEnumerable<Label> Labels(JsonElement element) =>
        Members(element, PluginViews.LabelProperties)
            .Where(property => property.Value.ValueKind == JsonValueKind.String)
            .Select(property => new Label(property.Name, property.Value.GetString()!));

    /// <summary>Every route reference of a view: the value of a member named in <see cref="PluginViews.RouteProperties"/>.</summary>
    /// <param name="element">The element to walk.</param>
    /// <returns>The raw values, as written.</returns>
    private static IEnumerable<JsonElement> RouteReferences(JsonElement element) =>
        Members(element, PluginViews.RouteProperties).Select(property => property.Value);

    /// <summary>Reads a route reference as the host does.</summary>
    /// <param name="reference">An object value of a route member.</param>
    /// <returns>The reference.</returns>
    private static PluginViewRoute RouteOf(JsonElement reference) =>
        reference.Deserialize<PluginViewRoute>(HostOptions)!;

    /// <summary>Whether a view's route reference names one of the plugin's dispatched routes.</summary>
    /// <param name="reference">The view's reference.</param>
    /// <param name="route">The dispatched route.</param>
    /// <returns><see langword="true"/> when the method and the template are the same.</returns>
    private static bool Reads(PluginViewRoute reference, HostRoute route) =>
        reference.Method == route.Method && string.Equals(reference.Path, route.Template, StringComparison.Ordinal);

    /// <summary>Parses a view file.</summary>
    /// <param name="path">The path inside the package.</param>
    /// <returns>The document's root.</returns>
    private static JsonElement View(string path) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(PackageFolder, path))).RootElement;

    /// <summary>Every declared route with its area.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>Client routes, then admin routes.</returns>
    private static IEnumerable<DeclaredRoute> Declared(PluginManifest manifest) =>
        manifest.Api.Client.Select(route => new DeclaredRoute(PluginArea.Client, route))
            .Concat(manifest.Api.Admin.Select(route => new DeclaredRoute(PluginArea.Admin, route)));

    /// <summary>The route the plugin dispatches for a declaration.</summary>
    /// <param name="declared">The declaration.</param>
    /// <returns>The area, method and template triple.</returns>
    private static HostRoute Dispatched(DeclaredRoute declared) =>
        new(declared.Area, declared.Route.Method, declared.Route.Path);

    /// <summary>The manifest is a version 2 app plugin, which sells nothing, with the plugin class as entry point and access to SSH, websites and databases.</summary>
    [Fact]
    public void Manifest_is_a_version_2_app_plugin_with_the_entry_point_and_hosting_access()
    {
        var manifest = Manifest();

        manifest.ManifestVersion.Should().Be(2);
        manifest.Id.Should().Be("innovayse-sites");
        manifest.Type.Should().Be(PluginType.App);
        manifest.EntryPoint.Should().Be(typeof(SitesPlugin).FullName);
        // The plugin contract level the host checks at install and load, not the SDK package version: the host accepts
        // exactly "1.0" and refused the package while it said "2.1".
        manifest.SdkVersion.Should().Be("1.0");
        manifest.HostAccess.Should().Equal(PluginHostAccess.Ssh, PluginHostAccess.Websites, PluginHostAccess.Databases, PluginHostAccess.Sales);
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_is_built_against_sdk_three()
    {
        var sdk = typeof(SitesPlugin).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        sdk.Version!.Major.Should().Be(3);
    }

    /// <summary>A <c>url(</c> reference that does not start with a fragment mark, so it points outside the document.</summary>
    /// <returns>The pattern, applied to a lower case attribute value.</returns>
    [GeneratedRegex(@"url\((?!#)", RegexOptions.CultureInvariant)]
    private static partial Regex ExternalUrlReference();

    /// <summary>Tells whether an icon attribute value reaches outside its own document through <c>url()</c>, in any letter case.</summary>
    /// <param name="value">The attribute value.</param>
    /// <returns><see langword="true"/> when the value holds a <c>url()</c> that is not a fragment of the same document.</returns>
    private static bool ReachesOutsideTheDocument(string value)
    {
        return ExternalUrlReference().IsMatch(value.ToLowerInvariant());
    }

    /// <summary>The icon check refuses a <c>url()</c> that leaves the document, in any letter case, and accepts a fragment of the same document.</summary>
    /// <param name="value">The attribute value.</param>
    /// <param name="refused">Whether the check must refuse it.</param>
    [Theory]
    [InlineData("url(#g)", false)]
    [InlineData("url(https://example.com/a.svg#g)", true)]
    [InlineData("URL(https://example.com/a.svg#g)", true)]
    [InlineData("url(other.svg#g)", true)]
    [InlineData("url( #g)", true)]
    [InlineData("#fff", false)]
    public void Icon_check_refuses_a_url_reference_that_leaves_the_document(string value, bool refused)
    {
        ReachesOutsideTheDocument(value).Should().Be(refused);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document (a gradient in the same document is fine).
    /// </summary>
    [Fact]
    public void Manifest_names_an_icon_that_is_a_plain_svg_inside_the_package()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(PackageFolder, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        icon.Should().Be("icon.svg");
        Manifest().Icon.Should().Be("icon.svg");
        manifest.RootElement.GetProperty("color").GetString().Should().MatchRegex("^#[0-9a-fA-F]{6}$");

        var path = Path.Combine(PackageFolder, icon!);
        File.Exists(path).Should().BeTrue("the icon plugin.json names must ship in the package");
        // The host and the marketplace refuse an icon over 256 KB. The Sonik mark is a detailed drawing, so it needs room.
        new FileInfo(path).Length.Should().BeLessThan(256 * 1024);

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        root.Name.LocalName.Should().Be("svg");
        root.Name.NamespaceName.Should().Be("http://www.w3.org/2000/svg");

        // A square viewBox keeps the mark sharp from 16 to 64 px in the admin panel and the marketplace.
        root.Attribute("viewBox")!.Value.Should().Be("0 0 32 32");

        var forbidden = new[] { "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set", "style" };
        foreach (var element in root.DescendantsAndSelf())
        {
            forbidden.Should().NotContain(element.Name.LocalName);

            foreach (var attribute in element.Attributes())
            {
                attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase).Should().BeFalse($"event handler {attribute.Name.LocalName} is not allowed");
                attribute.Name.LocalName.Should().NotBe("href", "an icon references nothing");

                if (attribute.Name.LocalName != "xmlns" && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    var value = attribute.Value.ToLowerInvariant();
                    value.Should().NotContain("javascript:");
                    value.Should().NotContain("http:");
                    value.Should().NotContain("https:");
                    value.Should().NotContain("data:");
                    // The brand mark paints its tile with a gradient defined in the same document, so a url() that points at a
                    // fragment of it is allowed; one that points anywhere else is not.
                    ReachesOutsideTheDocument(value).Should().BeFalse("{0} must not reach outside the icon", value);
                }
            }
        }
    }

    /// <summary>
    /// The host reserves the assembly prefix <c>Innovayse.Hostpanel.</c> for its own assemblies (<c>PLUGIN_HOST_ASSEMBLY_REFUSED</c>)
    /// and carves out exactly one namespace for plugins, <c>Innovayse.Hostpanel.Plugins.</c>, so the assembly and the entry
    /// point must live under it.
    /// </summary>
    [Fact]
    public void Assembly_and_entry_point_use_the_plugin_namespace_the_host_carves_out()
    {
        var assembly = typeof(SitesPlugin).Assembly.GetName().Name;

        assembly.Should().Be("Innovayse.Hostpanel.Plugins.Sites");
        assembly.Should().StartWith("Innovayse.Hostpanel.Plugins.");
        Manifest().EntryPoint.Should().StartWith("Innovayse.Hostpanel.Plugins.Sites.");
    }

    /// <summary>
    /// The host lists a plugin on the admin Integrations page, where its typed settings and connection status are edited,
    /// only when the manifest sets <c>showInIntegrations</c>; without it the settings had no page at all.
    /// </summary>
    [Fact]
    public void Manifest_shows_the_plugin_on_the_integrations_page_with_its_settings()
    {
        var manifest = Manifest();

        manifest.ShowInIntegrations.Should().BeTrue();
        (manifest.IntegrationsCategory ?? manifest.Category).Should().NotBeNullOrWhiteSpace();
        manifest.GetSettings().Select(s => s.Key).Should().Contain("sitesApiKey")
            .And.NotContain(["sitesApiBaseUrl", "aiApiBaseUrl", "ownerPrefix"]);
    }

    /// <summary>
    /// Every member of <c>plugin.json</c> is one the SDK reads: the manifest deserializes with unmapped members refused, so
    /// a misplaced or misspelled member (once <c>ui.externalOrigins</c>, <c>ui.admin.menu</c>, a slot's <c>products</c>)
    /// cannot be silently ignored. Which products a slot widget shows on is the host operator's binding, not the manifest's.
    /// </summary>
    [Fact]
    public void Manifest_has_no_member_the_sdk_does_not_read()
    {
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(PackageFolder, "plugin.json")))!;
        var strict = new JsonSerializerOptions(HostOptions) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

        // These members are read by the plugin marketplace from the package. The SDK maps "tags" only from 3.3.0 on and the host range
        // ("minHostVersion") from 3.4.0 on; the pinned SDK maps none of them, and a host that does not know a member ignores it.
        // "frameSubdomains" is read by hosts from 0.13.0 on (SDK 3.21.0), which frame the private stage website with it (preview.<domain>, or <label>-stage.<zone> from 0.14.0).
        // "license", "permissions", "documentationUrl" and "supportUrl" are the marketplace's own members. PluginListingTests and
        // ReleaseMetadataTests pin their form.
        foreach (var marketplaceMember in new[] { "tags", "license", "minHostVersion", "permissions", "documentationUrl", "supportUrl", "frameSubdomains" })
        {
            json.AsObject().Remove(marketplaceMember);
        }

        var read = () => json.Deserialize<PluginManifest>(strict);

        read.Should().NotThrow();
    }

    /// <summary>The manifest lets the host frame both the old <c>preview</c> and the new <c>stage</c> companion name.</summary>
    [Fact]
    public void Manifest_declares_the_preview_and_stage_frame_subdomains()
    {
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(PackageFolder, "plugin.json")))!;

        json["frameSubdomains"]!.AsArray().Select(node => node!.GetValue<string>()).Should().Equal("preview", "stage");
    }

    /// <summary>The plugin is served routes and UI only when it declares <c>endpoints</c>, which the class implements.</summary>
    [Fact]
    public void Manifest_declares_endpoints_and_the_plugin_implements_them()
    {
        Manifest().Capabilities.Should().Contain(PluginCapabilities.Endpoints);
        typeof(IPluginEndpoints).IsAssignableFrom(typeof(SitesPlugin)).Should().BeTrue();
    }

    /// <summary>The declared routes are exactly, and only once, the routes the plugin dispatches.</summary>
    [Fact]
    public void Declared_routes_are_exactly_the_routes_the_plugin_dispatches()
    {
        var declared = Declared(Manifest()).Select(Dispatched).ToList();
        var dispatched = typeof(HostRoutes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (HostRoute)field.GetValue(null)!).ToList();

        declared.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(dispatched);
    }

    /// <summary>Paths are host-shaped, client routes carry a known permission, admin routes none, and no two routes collide.</summary>
    [Fact]
    public void Routes_follow_the_hosts_path_permission_and_uniqueness_rules()
    {
        var declared = Declared(Manifest()).ToList();
        foreach (var entry in declared)
        {
            var route = entry.Route;
            route.Path.Should().StartWith("/", route.Path);
            route.Path[1..].Split('/').Should().OnlyContain(segment => RouteLiteral().IsMatch(segment) || RouteParameter().IsMatch(segment), route.Path);
            if (entry.Area == PluginArea.Client)
            {
                (route.Permission == PluginPermissions.Any || ClientPermissions.Contains(route.Permission)).Should().BeTrue(route.Path);
            }
            else
            {
                route.Permission.Should().BeNull(route.Path);
            }
        }

        foreach (var area in new[] { PluginArea.Client, PluginArea.Admin })
        {
            declared.Where(entry => entry.Area == area)
                .Select(entry => $"{entry.Route.Method} {RouteParameter().Replace(entry.Route.Path, "{}")}")
                .Should().OnlyHaveUniqueItems();
        }
    }

    /// <summary>
    /// Every client route but the dashboard card and the credits names the service, so the plugin can verify it belongs
    /// to the caller. The credits are the client's own, not a service's.
    /// </summary>
    [Fact]
    public void Client_routes_name_the_service_so_the_plugin_verifies_it()
    {
        Manifest().Api.Client
            .Where(route => route.Path is not (RouteTemplates.Dashboard or RouteTemplates.Credits))
            .Should().OnlyContain(route => route.Path.StartsWith("/services/{serviceId}/", StringComparison.Ordinal));
    }

    /// <summary>
    /// Create, publish and the preview link are strict; every write (create, publish, chat send, which spends AI credits and changes the site, and
    /// chat reset) needs PlaceNewOrders, while reads keep ViewProductsServices; only the chat send streams, under the heavy policy.
    /// </summary>
    [Fact]
    public void Create_and_publish_are_strict_and_guarded_and_chat_is_a_heavy_stream()
    {
        var routes = Declared(Manifest()).ToDictionary(Dispatched, entry => entry.Route);

        routes[HostRoutes.SiteCreate].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SitePublish].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SitePreviewLink].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SitePreviewLink].Permission.Should().Be("ViewProductsServices");
        routes[HostRoutes.SiteAdminLink].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SiteAdminLink].Permission.Should().Be("PlaceNewOrders", "its link changes the live site");
        routes[HostRoutes.SiteAdminFrame].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SiteAdminFrame].Permission.Should().Be("PlaceNewOrders", "its link changes the live site");
        routes[HostRoutes.SiteAdminPreviewFrame].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SiteAdminPreviewFrame].Permission.Should().Be("PlaceNewOrders", "its link signs the owner in to an admin");
        routes[HostRoutes.SitePreviewFrame].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SiteSelection].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.SiteCreate].Permission.Should().Be("PlaceNewOrders");
        routes[HostRoutes.SitePublish].Permission.Should().Be("PlaceNewOrders");
        routes[HostRoutes.ChatSend].Permission.Should().Be("PlaceNewOrders");
        routes[HostRoutes.ChatReset].Permission.Should().Be("PlaceNewOrders");
        routes[HostRoutes.Credits].Permission.Should().Be("ViewProductsServices");
        routes[HostRoutes.ConnectionStart].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[HostRoutes.ChatHistory].Permission.Should().Be("ViewProductsServices");
        routes[HostRoutes.ChatStatus].Permission.Should().Be("ViewProductsServices");
        routes[HostRoutes.ChatSend].Streaming.Should().BeTrue();
        routes[HostRoutes.ChatSend].RateLimit.Should().Be(PluginRateLimitPolicy.Heavy);
        routes.Where(pair => pair.Key != HostRoutes.ChatSend).Should().OnlyContain(pair => !pair.Value.Streaming);
    }

    /// <summary>Every widget names a slot of the SDK, asks only for context keys that slot offers, and the service widgets ask for the service.</summary>
    [Fact]
    public void Slots_are_known_offer_the_context_keys_and_service_widgets_ask_for_the_service()
    {
        foreach (var widget in Manifest().Ui.Slots)
        {
            var slot = PluginSlots.Find(widget.Slot);
            slot.Should().NotBeNull(widget.Slot);
            // "None break the rule", not OnlyContain: a widget may ask for no context key at all, and OnlyContain fails an empty set.
            widget.ContextKeys.Where(key => !slot!.Offers(key)).Should().BeEmpty(widget.Slot);
            if (slot!.Offers(PluginSlotContextKeys.ServiceId))
            {
                widget.ContextKeys.Should().Contain(PluginSlotContextKeys.ServiceId, widget.Slot);
            }
        }
    }

    /// <summary>A widget id is the host's safe shape and appears once per slot, so the operator's hide setting can name it.</summary>
    [Fact]
    public void Widget_ids_are_safe_and_unique_per_slot()
    {
        var slots = Manifest().Ui.Slots;

        slots.Should().OnlyContain(widget => RouteLiteral().IsMatch(widget.Id));
        slots.Select(widget => $"{widget.Slot} {widget.Id}").Should().OnlyHaveUniqueItems();
    }

    /// <summary>Views are schema 1 and every block kind is a string the SDK lists.</summary>
    [Fact]
    public void Views_are_schema_1_with_known_string_block_kinds()
    {
        foreach (var path in ViewFiles(Manifest()))
        {
            var view = View(path);
            view.GetProperty("schema").GetInt32().Should().Be(PluginViews.SchemaVersion, path);
            foreach (var block in Blocks(view.GetProperty("blocks")))
            {
                var kind = block.GetProperty("kind");
                kind.ValueKind.Should().Be(JsonValueKind.String, path);
                PluginViews.BlockKinds.Should().Contain(kind.GetString(), path);
            }
        }
    }

    /// <summary>Every route a view names is a method-and-path object that names exactly one route of the view's panel.</summary>
    [Fact]
    public void Views_name_declared_routes_of_their_area_by_method_and_path()
    {
        var manifest = Manifest();
        var declared = Declared(manifest).ToList();

        foreach (var shown in ShownViews(manifest))
        {
            var routes = declared.Where(entry => entry.Area == shown.Area).Select(entry => entry.Route).ToList();
            foreach (var reference in RouteReferences(View(shown.Path)))
            {
                reference.ValueKind.Should().Be(JsonValueKind.Object, shown.Path);
                var route = RouteOf(reference);
                routes.Count(declaredRoute => route.Names(declaredRoute)).Should().Be(1, $"{shown.Path}: {route.Method} {route.Path}");
            }
        }
    }

    /// <summary>Every <c>{parameter}</c> a slot view's routes need is a context key the widget asks for and its slot offers.</summary>
    [Fact]
    public void Slot_route_parameters_are_offered_by_the_slot_context()
    {
        foreach (var widget in Manifest().Ui.Slots)
        {
            var slot = PluginSlots.Find(widget.Slot)!;
            var parameters = RouteReferences(View(widget.View))
                .SelectMany(reference => RouteParameter().Matches(RouteOf(reference).Path))
                .Select(match => match.Value[1..^1])
                .Distinct(StringComparer.Ordinal);

            // A view whose routes take no parameter is valid, so the check is "none is unoffered" (OnlyContain fails an empty set).
            parameters.Where(parameter => !slot.Offers(parameter) || !widget.ContextKeys.Contains(parameter)).Should().BeEmpty(widget.View);
        }
    }

    /// <summary>A literal link in a view is relative to the panel or https, never another scheme.</summary>
    [Fact]
    public void View_links_are_relative_or_https()
    {
        foreach (var path in ViewFiles(Manifest()))
        {
            Members(View(path), ["href", "url"])
                .Where(property => property.Value.ValueKind == JsonValueKind.String)
                .Select(property => property.Value.GetString()!)
                // A view with no literal link is valid, so the check is "none is off-scheme" (OnlyContain fails an empty set).
                .Where(link => !((link.StartsWith('/') && !link.StartsWith("//", StringComparison.Ordinal))
                    || link.StartsWith("https://", StringComparison.Ordinal)))
                .Should().BeEmpty(path);
        }
    }

    /// <summary>Every view file is within the host's 256 KiB view limit.</summary>
    [Fact]
    public void View_files_are_at_most_256_KiB()
    {
        foreach (var path in ViewFiles(Manifest()))
        {
            new FileInfo(Path.Combine(PackageFolder, path)).Length.Should().BeLessThanOrEqualTo(MaxViewBytes, path);
        }
    }

    /// <summary>Every label is a text key of the host's shape, in all three locales, which share one key set and no empty value.</summary>
    [Fact]
    public void Every_label_key_is_in_all_three_locales_which_share_one_key_set_and_have_no_empty_value()
    {
        var manifest = Manifest();
        var manifestJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(PackageFolder, "plugin.json"))).RootElement;
        var keys = Labels(manifestJson.GetProperty("settings")).Concat(Labels(manifestJson.GetProperty("ui")))
            .Concat(ViewFiles(manifest).SelectMany(path => Labels(View(path))))
            .Select(label => label.Key)
            .ToHashSet();
        var english = Locale("en");

        keys.Should().OnlyContain(key => TextKey().IsMatch(key));
        foreach (var language in Languages)
        {
            var locale = Locale(language);
            locale.Keys.Should().BeEquivalentTo(english.Keys, language);
            locale.Values.Should().OnlyContain(value => !string.IsNullOrWhiteSpace(value), language);
            keys.Should().BeSubsetOf(locale.Keys, language);
        }
    }

    /// <summary>
    /// The plugin has two sources of text: the sentences it answers with (<see cref="Texts"/>) and the locales of the manifest
    /// that the views read. A key in both would mean one name for two texts that can drift apart, so the two share none, and
    /// each source holds every one of its keys in all three languages.
    /// </summary>
    [Fact]
    public void The_sentences_and_the_manifest_locales_share_no_key_and_each_is_complete_in_three_languages()
    {
        var sentenceKeys = Texts.Keys.ToList();

        foreach (var language in Languages)
        {
            Locale(language).Keys.Should().NotIntersectWith(sentenceKeys, language);
            sentenceKeys.Should().OnlyContain(key => !string.IsNullOrWhiteSpace(Texts.Get(key, language)), language);
        }
    }

    /// <summary>
    /// The plugin declares no product binding of its own: the host operator binds the slot widgets to products, and the host
    /// issues SSH access only for a service of a bound product, so a second list here could only disagree with it.
    /// </summary>
    [Fact]
    public void Product_binding_is_the_hosts_not_a_plugin_setting()
    {
        Manifest().Settings.Should().NotContain(setting => setting.Key.Contains("bound", StringComparison.OrdinalIgnoreCase));
        Manifest().Ui.Slots.Should().OnlyContain(slot => slot.ProductIds.Count == 0);
    }

    /// <summary>The site service key is a secret setting, no other setting is named like a key, and no package file holds a key value.</summary>
    [Fact]
    public void Secret_settings_are_secret_and_nothing_carries_a_key_value()
    {
        var settings = Manifest().Settings.ToDictionary(setting => setting.Key);

        settings["sitesApiKey"].Type.Should().Be(PluginSettingType.Secret);
        settings.Values.Where(setting => setting.Type != PluginSettingType.Secret)
            .Should().OnlyContain(setting => !setting.Key.Contains("key", StringComparison.OrdinalIgnoreCase)
                && !setting.Key.Contains("secret", StringComparison.OrdinalIgnoreCase)
                && !setting.Key.Contains("token", StringComparison.OrdinalIgnoreCase));
        foreach (var file in Directory.GetFiles(PackageFolder, "*.json", SearchOption.AllDirectories))
        {
            File.ReadAllText(file).Should().NotMatchRegex("(sk-|aik_[A-Za-z0-9_-]{43}|PRIVATE KEY|X-Api-Key|X-Service-Key)", file);
        }
    }

    /// <summary>The credits tab links each pack place to its checkout, and no view asks anybody for a key.</summary>
    [Fact]
    public void The_builder_links_every_pack_and_asks_for_no_key()
    {
        var view = View("views/builder.json");

        ReadersOf(view, HostRoutes.Credits).Should().Contain(["credits-balance", "buy1", "buy6"]);
        Directory.GetFiles(Path.Combine(PackageFolder, "views"), "*.json")
            .Should().OnlyContain(file => !File.ReadAllText(file).Contains("\"secret\"", StringComparison.Ordinal));
    }

    /// <summary>The plugin declares that it delivers what it sells and may manage offers.</summary>
    [Fact]
    public void The_manifest_declares_fulfilment_and_sales()
    {
        var manifest = Manifest();

        manifest.Capabilities.Should().Contain(PluginCapabilities.Fulfilment);
        manifest.HostAccess.Should().Contain(PluginHostAccess.Sales);
    }

    /// <summary>The ids of the view's blocks whose data source reads one of the given routes.</summary>
    /// <param name="view">The view.</param>
    /// <param name="routes">The routes read.</param>
    /// <returns>Block ids; <c>&lt;no id&gt;</c> for a reader that has none, so a test can refuse it.</returns>
    private static List<string> ReadersOf(JsonElement view, params HostRoute[] routes) =>
        Blocks(view)
            .Where(block => block.TryGetProperty("source", out var source)
                && routes.Any(route => Reads(RouteOf(source.GetProperty("route")), route)))
            .Select(block => block.TryGetProperty("id", out var id) ? id.GetString()! : "<no id>")
            .ToList();

    /// <summary>Strings of an array property.</summary>
    /// <param name="element">The object.</param>
    /// <param name="property">The array member.</param>
    /// <returns>Its strings; empty when the member is missing.</returns>
    private static List<string> StringsOf(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) ? value.EnumerateArray().Select(item => item.GetString()!).ToList() : [];

    /// <summary>A follow-up over the host's block limit makes the host refuse the whole package on install.</summary>
    [Fact]
    public void No_follow_up_refreshes_more_blocks_than_the_host_accepts()
    {
        var counts = Directory.GetFiles(Path.Combine(PackageFolder, "views"), "*.json")
            .SelectMany(file => FollowUpsOf(View(Path.GetRelativePath(PackageFolder, file))))
            .Select(followUp => StringsOf(followUp, "refresh").Count)
            .ToList();

        counts.Should().NotBeEmpty().And.OnlyContain(count => count <= PluginViews.MaxFollowUpRefresh);
    }

    /// <summary>Every follow-up at any depth of a view document.</summary>
    /// <param name="element">The element to search.</param>
    /// <returns>The follow-up objects.</returns>
    private static IEnumerable<JsonElement> FollowUpsOf(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(member =>
            member.NameEquals(PluginViews.FollowUpProperty) ? [member.Value] : FollowUpsOf(member.Value)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(FollowUpsOf),
        _ => [],
    };

    /// <summary>Creating a site reads the form and the workspace again, and every block that reads the site.</summary>
    [Fact]
    public void Creating_a_site_refreshes_the_form_the_workspace_and_every_reader_of_the_site()
    {
        var view = View("views/builder.json");
        var form = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "form" && block.GetProperty("id").GetString() == "createForm");

        Reads(RouteOf(form.GetProperty("submit").GetProperty("route")), HostRoutes.SiteCreate).Should().BeTrue();
        StringsOf(form.GetProperty("submit"), "refresh").Should().Contain(["createForm", "workspace", "sitePreview", "liveState"])
            .And.Contain(ReadersOf(view, HostRoutes.SiteGet, HostRoutes.SiteVersions));
    }

    /// <summary>
    /// The create form shows only on a service that can take a site and has none (status <c>none</c>; not while setting up,
    /// nor on a service the plugin does not build on, #71), and the workspace only with a site.
    /// </summary>
    [Fact]
    public void The_create_form_and_the_workspace_exclude_each_other()
    {
        var view = View("views/builder.json");
        var form = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "form" && block.GetProperty("id").GetString() == "createForm");
        var split = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "split");

        form.GetProperty("visibleWhen").GetProperty("field").GetString().Should().Be("status");
        form.GetProperty("visibleWhen").GetProperty("equals").GetString().Should().Be(SiteStatuses.None);
        split.GetProperty("visibleWhen").GetProperty("equals").GetBoolean().Should().BeTrue();
    }

    /// <summary>
    /// Creating is resumable: while it is begun and not finished, the form gives way to a finish action that calls create
    /// again and reads the form, itself and every reader of the site again.
    /// </summary>
    [Fact]
    public void A_pending_setup_hides_the_form_and_offers_the_finish_call()
    {
        var view = View("views/builder.json");
        var form = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "form" && block.GetProperty("id").GetString() == "createForm");
        var finish = Blocks(view).Single(block => block.TryGetProperty("id", out var id) && id.GetString() == "finishSetup");

        form.GetProperty("visibleWhen").GetProperty("equals").GetString().Should().NotBe(SiteStatuses.SettingUp);
        finish.GetProperty("kind").GetString().Should().Be("action");
        Reads(RouteOf(finish.GetProperty("route")), HostRoutes.SiteCreate).Should().BeTrue();
        Reads(RouteOf(finish.GetProperty("labelSource").GetProperty("route")), HostRoutes.SiteGet).Should().BeTrue();
        finish.GetProperty("labelSource").GetProperty("field").GetString().Should().Be("finishLabel");
        foreach (var repeating in new[] { form.GetProperty("submit"), finish })
        {
            // One press: the page calls create again until the reply holds the site. No SDK constant names the member yet.
            repeating.GetProperty("repeatUntil").GetProperty("field").GetString().Should().Be("hasSite");
            repeating.GetProperty("repeatUntil").GetProperty("equals").GetBoolean().Should().BeTrue();
        }

        finish.GetProperty("visibleWhen").GetProperty("field").GetString().Should().Be("setupPending");
        finish.GetProperty("visibleWhen").GetProperty("equals").GetBoolean().Should().BeTrue();
        StringsOf(finish, "refresh").Should().Contain(["createForm", "finishSetup", "workspace", "sitePreview", "liveState"])
            .And.Contain(ReadersOf(view, HostRoutes.SiteGet, HostRoutes.SiteVersions));
    }

    /// <summary>On a service the plugin builds no site on, the builder shows the note in place of the form (#71).</summary>
    [Fact]
    public void A_service_without_an_ai_site_shows_the_note_and_no_form()
    {
        var view = View("views/builder.json");
        var note = Blocks(view).Single(block => block.TryGetProperty("id", out var id) && id.GetString() == "elsewhere");

        note.GetProperty("kind").GetString().Should().Be("alert");
        Reads(RouteOf(note.GetProperty("visibleWhen").GetProperty("route")), HostRoutes.SiteGet).Should().BeTrue();
        note.GetProperty("visibleWhen").GetProperty("field").GetString().Should().Be("status");
        note.GetProperty("visibleWhen").GetProperty("equals").GetString().Should().Be(SiteStatuses.Elsewhere);
    }

    /// <summary>
    /// The builder is a workspace page whose frame shows the site, live and preview, and its admin, live and preview, in two
    /// groups; only the preview of the site offers element selection, read against the release the builder state names, and
    /// the chat sends it.
    /// </summary>
    [Fact]
    public void The_builder_frames_live_and_preview_and_only_the_preview_selects()
    {
        var page = Manifest().Ui.Client!.Pages.Should().ContainSingle().Subject;
        page.Layout.Should().Be("workspace");

        var blocks = Blocks(View(page.View)).ToList();
        var preview = blocks.Single(block => block.GetProperty("kind").GetString() == "preview");
        var sources = preview.GetProperty("sources").EnumerateArray().ToList();
        sources.Select(source => source.GetProperty("id").GetString()).Should().Equal("live", "preview", "admin", "admin-preview");

        // The host refuses an id with a capital letter, and with it the whole package.
        sources.Select(source => source.GetProperty("id").GetString()).Should().AllSatisfy(id => id.Should().MatchRegex("^[a-z0-9][a-z0-9_-]*$"));
        sources.Select(source => source.GetProperty("field").GetString()).Should().Equal("prodUrl", "url", "url", "url");
        sources.Select(source => source.GetProperty("label").GetString())
            .Should().Equal("preview.live", "preview.preview", "preview.live", "preview.preview");

        // The host refuses a block in which only some sources have a group.
        sources.Select(source => source.GetProperty("group").GetProperty("id").GetString()).Should().Equal("site", "site", "admin", "admin");
        sources.Select(source => source.GetProperty("group").GetProperty("label").GetString())
            .Should().Equal("preview.site", "preview.site", "preview.admin", "preview.admin");
        Reads(RouteOf(sources[1].GetProperty("route")), HostRoutes.SitePreviewFrame).Should().BeTrue();
        Reads(RouteOf(sources[2].GetProperty("route")), HostRoutes.SiteAdminFrame).Should().BeTrue();
        sources.Count(source => source.TryGetProperty("interactive", out var interactive) && interactive.GetBoolean()).Should().Be(2);
        sources[2].GetProperty("interactive").GetBoolean().Should().BeTrue("the owner works in the admin");
        var adminShown = sources[2].GetProperty("visibleWhen");
        Reads(RouteOf(adminShown.GetProperty("route")), HostRoutes.SiteState).Should().BeTrue();
        adminShown.GetProperty("field").GetString().Should().Be(BuilderStateFields.CanFrameAdmin);
        adminShown.GetProperty("equals").GetBoolean().Should().BeTrue();
        Reads(RouteOf(sources[3].GetProperty("route")), HostRoutes.SiteAdminPreviewFrame).Should().BeTrue();
        sources[3].GetProperty("interactive").GetBoolean().Should().BeTrue("the owner works in the preview's admin too");
        var previewAdminShown = sources[3].GetProperty("visibleWhen");
        Reads(RouteOf(previewAdminShown.GetProperty("route")), HostRoutes.SiteState).Should().BeTrue();
        previewAdminShown.GetProperty("field").GetString().Should().Be(BuilderStateFields.CanFramePreviewAdmin);
        previewAdminShown.GetProperty("equals").GetBoolean().Should().BeTrue();

        var selection = preview.GetProperty("selection");
        selection.GetProperty("sources").EnumerateArray().Select(source => source.GetString()).Should().Equal("preview");
        Reads(RouteOf(selection.GetProperty("route")), HostRoutes.SiteSelection).Should().BeTrue();
        selection.GetProperty("release").GetProperty("field").GetString().Should().Be(BuilderStateFields.PreviewRelease);
        Reads(RouteOf(selection.GetProperty("release").GetProperty("route")), HostRoutes.SiteState).Should().BeTrue();

        blocks.Single(block => block.GetProperty("kind").GetString() == "chat").GetProperty("selection").GetBoolean().Should().BeTrue();
    }

    /// <summary>
    /// The Preview action asks the plugin for a link and opens the address it answers in a new tab, and shows only while the
    /// preview can be opened. The member is the host's <c>openUrlFrom</c>, which no SDK constant names yet, so it is pinned here.
    /// </summary>
    [Fact]
    public void The_preview_action_opens_the_issued_link_and_shows_only_while_it_can_be_opened()
    {
        var view = View("views/builder.json");
        var preview = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "action"
            && Reads(RouteOf(block.GetProperty("route")), HostRoutes.SitePreviewLink));

        preview.GetProperty("openUrlFrom").GetString().Should().Be("url");
        preview.GetProperty("visibleWhen").GetProperty("field").GetString().Should().Be(BuilderStateFields.CanPreview);
        preview.GetProperty("visibleWhen").GetProperty("equals").GetBoolean().Should().BeTrue();
        Reads(RouteOf(preview.GetProperty("visibleWhen").GetProperty("route")), HostRoutes.SiteState).Should().BeTrue();
    }

    /// <summary>The Site admin action opens the address the plugin answers in a new tab, and shows only while a version is live.</summary>
    [Fact]
    public void The_site_admin_action_opens_the_issued_link_and_shows_only_on_a_live_site()
    {
        var admin = Blocks(View("views/builder.json")).Single(block => block.GetProperty("kind").GetString() == "action"
            && Reads(RouteOf(block.GetProperty("route")), HostRoutes.SiteAdminLink));

        admin.GetProperty("openUrlFrom").GetString().Should().Be("url");
        admin.GetProperty("visibleWhen").GetProperty("field").GetString().Should().Be("canRedeploy");
        admin.GetProperty("visibleWhen").GetProperty("equals").GetBoolean().Should().BeTrue();
    }

    /// <summary>The stage product is gone from the manifest: no setting names one, and no label speaks of a stage.</summary>
    [Fact]
    public void The_stage_product_leaves_no_trace_in_the_package()
    {
        Manifest().Settings.Select(setting => setting.Key).Should().NotContain("stageProductIds");
        foreach (var file in Directory.GetFiles(PackageFolder, "*.json", SearchOption.AllDirectories))
        {
            // The companion frame label "stage" in frameSubdomains is the one allowed mention.
            File.ReadAllText(file).Replace("\"stage\"", string.Empty).Should().NotContainEquivalentOf("stage", file);
        }
    }

    /// <summary>A chat turn reads the top line, the preview, the versions and the domain again.</summary>
    [Fact]
    public void A_chat_turn_refreshes_the_top_line_the_preview_and_the_versions()
    {
        var view = View("views/builder.json");
        var chat = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "chat");

        StringsOf(chat, "refresh").Should().Contain(["liveState", "publish", "sitePreview"]).And.Contain(ReadersOf(view, HostRoutes.SiteGet, HostRoutes.SiteVersions));
    }

    /// <summary>Starting a new conversation refreshes the chat, so the old thread leaves the screen with the server's.</summary>
    [Fact]
    public void A_new_conversation_refreshes_the_chat()
    {
        var view = View("views/builder.json");
        var chat = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "chat");
        var reset = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "action"
            && Reads(RouteOf(block.GetProperty("route")), HostRoutes.ChatReset));

        chat.TryGetProperty("id", out var id).Should().BeTrue();
        StringsOf(reset, "refresh").Should().Equal(id.GetString());
    }

    /// <summary>Publish shows only when a version is ready and follows the publish to its end without a reload.</summary>
    [Fact]
    public void Publish_shows_when_ready_and_follows_its_result()
    {
        var view = View("views/builder.json");
        var publish = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "action"
            && Reads(RouteOf(block.GetProperty("route")), HostRoutes.SitePublish));

        publish.GetProperty("visibleWhen").GetProperty("field").GetString().Should().Be("canPublish");
        var body = publish.GetProperty("bodySource");
        Reads(RouteOf(body.GetProperty("route")), HostRoutes.SiteState).Should().BeTrue();
        Reads(RouteOf(publish.GetProperty("labelSource").GetProperty("route")), HostRoutes.SiteState).Should().BeTrue();
        body.GetProperty("fields").GetProperty("expectedVersion").GetString().Should().Be("publishVersion");
        var followUp = publish.GetProperty("followUp");
        followUp.GetProperty("until").GetProperty("field").GetString().Should().Be("publishState");
        StringsOf(followUp, "refresh").Should().Contain(["liveState", "publishFailed", "sitePreview"]).And.Contain(ReadersOf(view, HostRoutes.SiteGet, HostRoutes.SiteVersions));
    }

    /// <summary>A literal path segment, and the widget id shape: lowercase letters, digits, hyphens and underscores.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9][a-z0-9_-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex RouteLiteral();

    /// <summary>A <c>{parameter}</c> path segment.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("\\{[A-Za-z][A-Za-z0-9]*\\}", RegexOptions.CultureInvariant)]
    private static partial Regex RouteParameter();

    /// <summary>The host's locale text key: dotted segments starting with a letter (<c>PluginManifestValidator</c>).</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_-]*(\.[A-Za-z0-9_-]+)+\z", RegexOptions.CultureInvariant)]
    private static partial Regex TextKey();
}
