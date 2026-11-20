namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>The body of a rollback in the site service.</summary>
/// <param name="ExpectedVersion">The version meant to be undone.</param>
internal sealed record RollbackBody(int ExpectedVersion);
