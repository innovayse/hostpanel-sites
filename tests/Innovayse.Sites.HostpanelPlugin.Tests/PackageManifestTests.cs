using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Innovayse.SDK.Plugins.Enums;
using Innovayse.SDK.Plugins.Host;
using Innovayse.SDK.Plugins.Manifest;
using Innovayse.SDK.Plugins.Slots;
using Innovayse.SDK.Plugins.Ui;
using Innovayse.Sites.HostpanelPlugin.Endpoints;
using Innovayse.Sites.HostpanelPlugin.Tests.Fakes;

namespace Innovayse.Sites.HostpanelPlugin.Tests;

/// <summary>
/// The package's manifest, locales and views, read as the host reads them and held to the host's rules
/// (<c>PluginManifestValidator</c>): the <c>api.client</c> and <c>api.admin</c> routes are exactly the ones the plugin
/// dispatches (<see cref="Routes"/>), slots and block kinds are the SDK's, every label key exists in the three
/// locales, and nothing names a key value.
/// </summary>
public sealed partial class PackageManifestTests
{
    /// <summary>The host reads manifests case-insensitively with camelCase string enums.</summary>
    private static readonly JsonSerializerOptions HostOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The client permission names the host accepts on a client declaration (its <c>ClientPermission</c> flags).</summary>
    private static readonly string[] ClientPermissions =
    [
        "Any", "ModifyMasterProfile", "ViewManageContacts", "ViewProductsServices", "ViewModifyPasswords",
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

    private static PluginManifest Manifest() =>
        JsonSerializer.Deserialize<PluginManifest>(File.ReadAllText(Path.Combine(PackageFolder, "plugin.json")), HostOptions)!;

    private static Dictionary<string, string> Locale(string language) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(PackageFolder, "locales", $"{language}.json")))!;

    private static IEnumerable<string> ViewFiles(PluginManifest manifest) =>
        (manifest.Ui?.Slots.Select(slot => slot.View) ?? [])
            .Concat(manifest.Ui?.Client?.Pages.Select(page => page.View) ?? [])
            .Concat(manifest.Ui?.Admin?.Pages.Select(page => page.View) ?? [])
            .Distinct(StringComparer.Ordinal);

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

    private static IEnumerable<(string Property, string Key)> Labels(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (PluginViews.LabelProperties.Contains(property.Name) && property.Value.ValueKind == JsonValueKind.String)
                {
                    yield return (property.Name, property.Value.GetString()!);
                }

                foreach (var nested in Labels(property.Value))
                {
                    yield return nested;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in Labels(item))
                {
                    yield return nested;
                }
            }
        }
    }

    private static IEnumerable<string> RouteReferences(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name is "route" or "send" or "history" && property.Value.ValueKind == JsonValueKind.String)
                {
                    yield return property.Value.GetString()!;
                }

                foreach (var nested in RouteReferences(property.Value))
                {
                    yield return nested;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in RouteReferences(item))
                {
                    yield return nested;
                }
            }
        }
    }

    private static JsonElement View(string path) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(PackageFolder, path))).RootElement;

    [Fact]
    public void Manifest_is_a_version_2_fulfilment_plugin_with_the_entry_point_and_ssh_access()
    {
        var manifest = Manifest();

        manifest.ManifestVersion.Should().Be(2);
        manifest.Id.Should().Be("innovayse-sites");
        manifest.Type.Should().Be(PluginType.Fulfilment);
        manifest.EntryPoint.Should().Be(typeof(SitesPlugin).FullName);
        manifest.SdkVersion.Should().Be("2.1");
        manifest.HostAccess.Should().Equal(PluginHostAccess.Ssh);
    }

    /// <summary>Every declared route with its area, as the host matches calls against it.</summary>
    private static IEnumerable<(PluginArea Area, PluginRoute Route)> Declared(PluginManifest manifest) =>
        manifest.Api!.Client.Select(route => (PluginArea.Client, route)).Concat(manifest.Api.Admin.Select(route => (PluginArea.Admin, route)));

    /// <summary>The route the plugin dispatches for a declaration.</summary>
    private static HostRoute Dispatched((PluginArea Area, PluginRoute Route) declared) =>
        new(declared.Area, declared.Route.Method, declared.Route.Path);

    [Fact]
    public void Declared_routes_are_exactly_the_routes_the_plugin_dispatches()
    {
        var declared = Declared(Manifest()).Select(Dispatched).ToList();
        var dispatched = typeof(Routes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (HostRoute)field.GetValue(null)!).ToList();

        declared.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(dispatched);
    }

    [Fact]
    public void Routes_follow_the_hosts_path_permission_and_uniqueness_rules()
    {
        foreach (var (area, route) in Declared(Manifest()))
        {
            route.Path.Should().StartWith("/", route.Path);
            route.Path[1..].Split('/').Should().OnlyContain(segment => RouteLiteral().IsMatch(segment) || RouteParameter().IsMatch(segment), route.Path);
            if (area == PluginArea.Client)
            {
                ClientPermissions.Should().Contain(route.Permission, route.Path);
            }
            else
            {
                route.Permission.Should().BeNull(route.Path);
            }
        }

        foreach (var area in new[] { PluginArea.Client, PluginArea.Admin })
        {
            Declared(Manifest()).Where(entry => entry.Area == area)
                .Select(entry => (entry.Route.Method, Shape: RouteParameter().Replace(entry.Route.Path, "{}")))
                .Should().OnlyHaveUniqueItems();
        }
    }

    [Fact]
    public void Client_routes_name_the_service_so_the_plugin_verifies_it()
    {
        Manifest().Api!.Client
            .Where(route => route.Path != RouteTemplates.DashboardCredits)
            .Should().OnlyContain(route => route.Path.StartsWith("/services/{serviceId}/", StringComparison.Ordinal));
    }

    [Fact]
    public void Create_and_publish_are_strict_and_guarded_and_chat_is_a_heavy_stream()
    {
        var routes = Declared(Manifest()).ToDictionary(Dispatched, entry => entry.Route);

        routes[Routes.SiteCreate].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[Routes.SitePublish].RateLimit.Should().Be(PluginRateLimitPolicy.Strict);
        routes[Routes.SiteCreate].Permission.Should().Be("PlaceNewOrders");
        routes[Routes.SitePublish].Permission.Should().Be("PlaceNewOrders");
        routes[Routes.ChatSend].Streaming.Should().BeTrue();
        routes[Routes.ChatSend].RateLimit.Should().Be(PluginRateLimitPolicy.Heavy);
        routes.Where(pair => pair.Key != Routes.ChatSend).Should().OnlyContain(pair => !pair.Value.Streaming);
    }

    [Fact]
    public void Slots_are_known_and_service_widgets_show_only_on_bound_products()
    {
        var slots = Manifest().Ui!.Slots;

        slots.Should().OnlyContain(widget => PluginSlots.All.Any(slot => slot.Id == widget.Slot));
        slots.Where(widget => widget.Slot.Contains("service", StringComparison.Ordinal))
            .Should().OnlyContain(widget => widget.Products == PluginSlotProducts.Bound);
    }

    [Fact]
    public void Views_are_schema_1_with_known_block_kinds_and_declared_routes()
    {
        var manifest = Manifest();
        var routes = manifest.Api!.Routes.Select(route => route.Id).ToHashSet();

        foreach (var path in ViewFiles(manifest))
        {
            var view = View(path);
            view.GetProperty("schema").GetInt32().Should().Be(PluginViews.SchemaVersion, path);
            Blocks(view.GetProperty("blocks")).Select(block => block.GetProperty("kind").GetString())
                .Should().OnlyContain(kind => PluginViews.BlockKinds.Contains(kind!), path);
            RouteReferences(view).Should().OnlyContain(route => routes.Contains(route), path);
        }
    }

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

        foreach (var language in Languages)
        {
            var locale = Locale(language);
            locale.Keys.Should().BeEquivalentTo(english.Keys, language);
            locale.Values.Should().OnlyContain(value => !string.IsNullOrWhiteSpace(value), language);
            keys.Should().BeSubsetOf(locale.Keys, language);
        }
    }

    [Fact]
    public void Bound_products_is_a_declared_required_setting_the_admin_can_save()
    {
        var setting = Manifest().Settings.Single(setting => setting.Key == "bound_products");

        setting.Required.Should().BeTrue();
        setting.Type.Should().Be(PluginSettingType.Text);
    }

    [Fact]
    public void Secret_settings_are_secret_and_nothing_carries_a_key_value()
    {
        var settings = Manifest().Settings.ToDictionary(setting => setting.Key);

        settings["sitesApiKey"].Type.Should().Be(PluginSettingType.Secret);
        settings["aiServiceKey"].Type.Should().Be(PluginSettingType.Secret);
        settings.Values.Where(setting => setting.Type != PluginSettingType.Secret)
            .Should().OnlyContain(setting => !setting.Key.Contains("key", StringComparison.OrdinalIgnoreCase)
                && !setting.Key.Contains("secret", StringComparison.OrdinalIgnoreCase)
                && !setting.Key.Contains("token", StringComparison.OrdinalIgnoreCase));
        foreach (var file in Directory.GetFiles(PackageFolder, "*.json", SearchOption.AllDirectories))
        {
            File.ReadAllText(file).Should().NotMatchRegex("(sk-|PRIVATE KEY|X-Api-Key|X-Service-Key)", file);
        }
    }

    /// <summary>The ids of the service tab's blocks that read one of the given routes.</summary>
    private static List<string> ReadersOf(JsonElement view, params string[] routes) =>
        Blocks(view)
            .Where(block => block.TryGetProperty("source", out var source) && routes.Contains(source.GetProperty("route").GetString()))
            .Select(block => block.TryGetProperty("id", out var id) ? id.GetString()! : "<no id>")
            .ToList();

    /// <summary>Strings of an array property.</summary>
    private static List<string> StringsOf(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) ? value.EnumerateArray().Select(item => item.GetString()!).ToList() : [];

    [Fact]
    public void Creating_a_site_refreshes_every_block_that_reads_the_site()
    {
        var view = View("views/service-site.json");
        var form = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "form"
            && block.GetProperty("submit").GetProperty("route").GetString() == "site.create");

        var readers = ReadersOf(view, "site.get", "site.versions", "site.credits");

        readers.Should().NotContain("<no id>");
        StringsOf(form.GetProperty("submit"), "refresh").Should().BeEquivalentTo(readers.Distinct());
    }

    [Fact]
    public void A_chat_turn_refreshes_the_credits_the_site_and_its_versions()
    {
        var view = View("views/service-site.json");
        var chat = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "chat");

        StringsOf(chat, "refresh").Should().BeEquivalentTo(ReadersOf(view, "site.get", "site.versions", "site.credits").Distinct());
    }

    [Fact]
    public void Publishing_refreshes_the_site_and_its_versions()
    {
        var view = View("views/service-site.json");
        var publish = Blocks(view).Single(block => block.GetProperty("kind").GetString() == "action"
            && block.GetProperty("route").GetString() == "site.publish");

        StringsOf(publish, "refresh").Should().Contain(ReadersOf(view, "site.get", "site.versions"));
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex RouteLiteral();

    [GeneratedRegex("\\{[A-Za-z][A-Za-z0-9]*\\}", RegexOptions.CultureInvariant)]
    private static partial Regex RouteParameter();
}
