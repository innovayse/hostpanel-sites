using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests;

/// <summary>The entry point the host builds: one type for the endpoints, the status line and the delivery of credit packs.</summary>
public sealed class SitesPluginTests
{
    /// <summary>The entry point implements the endpoints, the status line and the fulfilment hooks, and takes the plugin-wide store.</summary>
    [Fact]
    public void Entry_point_serves_endpoints_status_and_fulfilment()
    {
        var type = typeof(SitesPlugin);

        type.Should().Implement<IPluginEndpoints>().And.Implement<IPluginStatus>();
        type.Should().Implement<IFulfilmentPlugin>();
        type.GetConstructors().Should().ContainSingle(ctor => ctor.IsPublic
            && ctor.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[]
            {
                typeof(IConfiguration), typeof(IHttpClientFactory), typeof(ILogger<SitesPlugin>), typeof(TimeProvider), typeof(IDataProtectionProvider), typeof(IPluginStore),
            }));
    }

    /// <summary>The settings are read once per plugin instance, however many calls and checks follow.</summary>
    [Fact]
    public async Task The_settings_are_read_once_per_plugin_instance()
    {
        var configuration = new CountingConfiguration(PluginSettingsTests.Config(PluginSettingsTests.Valid()));
        var http = new FakeHttp()
            .On(HttpMethod.Get, "/api/v1/access/whoami", HttpStatusCode.OK, "{}")
            .On(HttpMethod.Get, "/v1/key/sites/conversations/", HttpStatusCode.Unauthorized, "{}");
        var plugin = new SitesPlugin(configuration, http, NullLogger<SitesPlugin>.Instance, TimeProvider.System, new EphemeralDataProtectionProvider(), new FakeStore());

        await plugin.GetStatusAsync(CancellationToken.None);
        var readsAfterFirst = configuration.Reads;
        await plugin.GetStatusAsync(CancellationToken.None);

        readsAfterFirst.Should().BePositive();
        configuration.Reads.Should().Be(readsAfterFirst);
    }

    /// <summary>The invalid settings are read once too, and every call after the first reports the same field.</summary>
    [Fact]
    public async Task Invalid_settings_are_read_once_and_every_call_reports_the_same_field()
    {
        var values = PluginSettingsTests.Valid();
        values["integration:innovayse-sites:ownerPrefix"] = "BAD PREFIX";
        var configuration = new CountingConfiguration(PluginSettingsTests.Config(values));
        var plugin = new SitesPlugin(configuration, new FakeHttp(), NullLogger<SitesPlugin>.Instance, TimeProvider.System, new EphemeralDataProtectionProvider(), new FakeStore());

        var first = await plugin.GetStatusAsync(CancellationToken.None);
        var readsAfterFirst = configuration.Reads;
        var second = await plugin.GetStatusAsync(CancellationToken.None);

        second.Should().Be(first);
        first.Detail.Should().Contain("ownerPrefix");
        configuration.Reads.Should().Be(readsAfterFirst);
    }

    /// <summary>Entry point is named as the manifest names it.</summary>
    [Fact]
    public void Entry_point_is_named_as_the_manifest_names_it()
    {
        typeof(SitesPlugin).FullName.Should().Be("Innovayse.Hostpanel.Plugins.Sites.Application.SitesPlugin");
        typeof(SitesPlugin).Assembly.GetName().Name.Should().Be("Innovayse.Hostpanel.Plugins.Sites");
    }
}
