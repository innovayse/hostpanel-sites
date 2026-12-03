namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Selection;

/// <summary>How a selection claim compares with the release on the preview.</summary>
internal enum SelectionCheck
{
    /// <summary>The claim names the release on the preview and every id is a field of the version behind it.</summary>
    Valid,

    /// <summary>The claim names a release that is no longer on the preview: the ids may name other content now.</summary>
    Stale,

    /// <summary>At least one id is not a field of the version on the preview.</summary>
    Unknown,

    /// <summary>The elements could not be read: the site service failed or did not answer in time.</summary>
    Unavailable,
}
