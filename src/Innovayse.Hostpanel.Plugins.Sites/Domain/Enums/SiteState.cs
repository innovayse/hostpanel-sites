namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>
/// How far a site's creation got, in the order the steps run. Stored by name; a record written before the values were
/// numbered from 1 that holds a number is read by <see cref="SiteStateJsonConverter"/> with the old numbering, and the
/// retired name <c>StageBound</c> reads as <see cref="Creating"/>. The value 3 belonged to that retired state and is not reused.
/// </summary>
internal enum SiteState
{
    /// <summary>Started: the site may exist, the live target is not set yet. The next create call resumes it.</summary>
    Creating = 1,

    /// <summary>Created: both websites and both databases exist and are prepared.</summary>
    Ready = 2,

    /// <summary>The site exists and its live target, with the preview domain, is set. The websites are next.</summary>
    Targeted = 4,

    /// <summary>The live and the preview website exist in the hosting account. The databases are next.</summary>
    WebsitesReady = 5,

    /// <summary>The live environment has its database and is prepared; the preview environment is next.</summary>
    LivePrepared = 6,
}
