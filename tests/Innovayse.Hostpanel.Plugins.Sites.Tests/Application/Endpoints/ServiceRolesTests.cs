using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints;

/// <summary>
/// <see cref="ServiceRoles"/>: which of the caller's services is the live hosting of a site (products 4, 7) or AI
/// credits (6), and the gates a route passes before any upstream call.
/// </summary>
public sealed class ServiceRolesTests
{
    /// <summary>The service role resolver over the valid test settings.</summary>
    /// <returns>The resolver.</returns>
    private static ServiceRoles Roles() => new(FulfilmentTestData.Settings());

    /// <summary>A live hosting service of the caller is found with its status.</summary>
    [Fact]
    public async Task A_live_hosting_service_of_the_caller_is_found_with_its_status()
    {
        var host = new FakeHostApi().With(10, 4).With(12, 6);

        var snapshot = await Roles().ReadAsync(host, 10, CancellationToken.None);

        snapshot.Prod!.Id.Should().Be(10);
        snapshot.ProdIsActive.Should().BeTrue();
        snapshot.HasActiveCredits.Should().BeTrue();
    }

    /// <summary>A service the host does not list for the caller is not found; which products a site builds on is the host's binding, not read here.</summary>
    /// <param name="serviceId">The service id the route is called with.</param>
    [Theory]
    [InlineData(11)]
    [InlineData(99)]
    public async Task A_service_that_is_not_the_callers_is_not_found(int serviceId)
    {
        var host = new FakeHostApi().With(10, 4).With(12, 6);

        (await Roles().ReadAsync(host, serviceId, CancellationToken.None)).Prod.Should().BeNull();
    }

    /// <summary>A suspended live hosting service is found but not active.</summary>
    [Fact]
    public async Task A_suspended_live_hosting_service_is_found_but_not_active()
    {
        var host = new FakeHostApi().With(10, 4, PluginServiceStatus.Suspended);

        var snapshot = await Roles().ReadAsync(host, 10, CancellationToken.None);

        snapshot.Prod.Should().NotBeNull();
        snapshot.ProdIsActive.Should().BeFalse();
    }

    /// <summary>Without an active credits service there are no credits.</summary>
    [Fact]
    public async Task Without_an_active_credits_service_there_are_no_credits()
    {
        var host = new FakeHostApi().With(10, 4).With(12, 6, PluginServiceStatus.Terminated);

        (await Roles().ReadAsync(host, 10, CancellationToken.None)).HasActiveCredits.Should().BeFalse();
    }
}
