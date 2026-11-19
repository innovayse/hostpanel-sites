namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>
/// The two environments of a site, both living in the client's own hosting account. <see cref="Stage"/> is the private
/// preview and <see cref="Prod"/> the live site; the names are the ones innovayse-sites routes on, so a client never sees
/// them. Never persisted and never sent as a number: <c>SiteEnvironmentExtensions.ToPathSegment</c> is its only wire form.
/// </summary>
internal enum SiteEnvironment
{
    /// <summary>The private preview, where every version is looked at before it is published.</summary>
    Stage = 1,

    /// <summary>The live site.</summary>
    Prod = 2,
}
