namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A deployment innovayse-sites started.</summary>
/// <param name="Id">Deployment id.</param>
/// <param name="VersionNumber">The version deployed.</param>
/// <param name="Status">Its status.</param>
internal sealed record DeploymentInfo(Guid Id, int VersionNumber, string Status);
