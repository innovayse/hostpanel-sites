using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Sites.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests;

/// <summary>The entry point the host builds: one type for the fulfilment hooks, the endpoints and the status line.</summary>
public sealed class SitesPluginTests
{
    /// <summary>Entry point implements the three contracts.</summary>
    [Fact]
    public void Entry_point_implements_the_three_contracts()
    {
        var type = typeof(SitesPlugin);

        type.Should().Implement<IFulfilmentPlugin>().And.Implement<IPluginEndpoints>().And.Implement<IPluginStatus>();
        type.GetConstructors().Should().ContainSingle(ctor => ctor.IsPublic
            && ctor.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[]
            {
                typeof(IConfiguration), typeof(IHttpClientFactory), typeof(ILogger<SitesPlugin>), typeof(TimeProvider),
            }));
    }

    /// <summary>Entry point is named as the manifest names it.</summary>
    [Fact]
    public void Entry_point_is_named_as_the_manifest_names_it()
    {
        typeof(SitesPlugin).FullName.Should().Be("Innovayse.Hostpanel.Plugins.Sites.Application.SitesPlugin");
        typeof(SitesPlugin).Assembly.GetName().Name.Should().Be("Innovayse.Hostpanel.Plugins.Sites");
    }
}
