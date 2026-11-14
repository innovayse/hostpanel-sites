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

    /// <summary>
    /// The site exists and its stage target is set; the live target is set by the next create call. Each call binds one
    /// target only, so no call runs two slow key issues inside the host's time limit for a plugin route.
    /// </summary>
    StageBound = 3,
}
