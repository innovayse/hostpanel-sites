namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A deployment innovayse-sites started.</summary>
/// <param name="Id">The deployment's id in innovayse-sites.</param>
/// <param name="VersionNumber">The number of the version deployed.</param>
/// <param name="Status">The deployment status name, as innovayse-sites writes it.</param>
internal sealed record DeploymentInfo(Guid Id, int VersionNumber, string Status);
