using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Fulfilment;
using Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Application.Endpoints;

/// <summary>
/// <see cref="ServiceRoles"/>: which of the caller's services is the live hosting of a site (products 4, 7), a stage
/// account (5) or AI credits (6), and the gates a route passes before any upstream call.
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
        var host = new FakeHostApi().With(10, 4).With(11, 5).With(12, 6);

        var snapshot = await Roles().ReadAsync(host, 10, CancellationToken.None);

        snapshot.Prod!.Id.Should().Be(10);
        snapshot.ProdIsActive.Should().BeTrue();
        snapshot.HasActiveCredits.Should().BeTrue();
    }

    /// <summary>A service that is not live hosting or not the callers is not found.</summary>
    /// <param name="serviceId">The service id the route is called with.</param>
    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(99)]
    public async Task A_service_that_is_not_live_hosting_or_not_the_callers_is_not_found(int serviceId)
    {
        var host = new FakeHostApi().With(10, 4).With(11, 5).With(12, 6);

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

    /// <summary>The free stage is an active stage service no other live service uses.</summary>
    [Fact]
    public async Task The_free_stage_is_an_active_stage_service_no_other_live_service_uses()
    {
        var host = new FakeHostApi().With(10, 4).With(20, 4).With(11, 5, PluginServiceStatus.Pending).With(13, 5).With(14, 5);
        var store = new FakeStore();
        var links = new SiteLinks(store, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        await links.ClaimStageAsync(13, 20, CancellationToken.None);

        var snapshot = await Roles().ReadAsync(host, 10, CancellationToken.None);

        (await snapshot.FreeStageAsync(links, CancellationToken.None))!.Id.Should().Be(14);
    }

    /// <summary>A stage already claimed by the same live service is its own.</summary>
    [Fact]
    public async Task A_stage_already_claimed_by_the_same_live_service_is_its_own()
    {
        var host = new FakeHostApi().With(10, 4).With(13, 5);
        var links = new SiteLinks(new FakeStore(), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        await links.ClaimStageAsync(13, 10, CancellationToken.None);

        var snapshot = await Roles().ReadAsync(host, 10, CancellationToken.None);

        (await snapshot.FreeStageAsync(links, CancellationToken.None))!.Id.Should().Be(13);
    }

    /// <summary>Without an active credits service there are no credits.</summary>
    [Fact]
    public async Task Without_an_active_credits_service_there_are_no_credits()
    {
        var host = new FakeHostApi().With(10, 4).With(12, 6, PluginServiceStatus.Terminated);

        (await Roles().ReadAsync(host, 10, CancellationToken.None)).HasActiveCredits.Should().BeFalse();
    }
}
