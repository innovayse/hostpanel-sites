namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A deployment the site service started.</summary>
/// <param name="Id">The deployment's id in the site service.</param>
/// <param name="VersionNumber">The number of the version deployed.</param>
/// <param name="Status">The deployment status name, as the site service writes it.</param>
internal sealed record DeploymentInfo(Guid Id, int VersionNumber, string Status);
