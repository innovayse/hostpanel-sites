namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>
/// How far a site's creation got. Stored by name; a record written before the values were numbered from 1 that holds
/// a number is read by <see cref="SiteStateJsonConverter"/> with the old numbering.
/// </summary>
internal enum SiteState
{
    /// <summary>Started; the next create resumes it.</summary>
    Creating = 1,

    /// <summary>Created, both targets set.</summary>
    Ready = 2,
}
