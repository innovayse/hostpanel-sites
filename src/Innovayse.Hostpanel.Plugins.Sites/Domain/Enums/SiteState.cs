namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>How far a site's creation got.</summary>
internal enum SiteState
{
    /// <summary>Started; the next create resumes it.</summary>
    Creating,

    /// <summary>Created, both targets set.</summary>
    Ready,
}
