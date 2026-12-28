namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>
/// The names, on the wire, of the members of the builder's state that a view or a result card reads by name. A card's
/// condition cannot take them from the record the way code can, so they are written once here and a test pins each to
/// the member it names; a renamed member then fails a test instead of leaving a card reading a field that is not there.
/// </summary>
internal static class BuilderStateFields
{
    /// <summary>Whether the private preview can be opened: <c>CanPreview</c>.</summary>
    public const string CanPreview = "canPreview";

    /// <summary>Whether the live site's admin can be shown inside the builder: <c>CanFrameAdmin</c>.</summary>
    public const string CanFrameAdmin = "canFrameAdmin";

    /// <summary>Whether the private preview's admin can be shown inside the builder: <c>CanFramePreviewAdmin</c>.</summary>
    public const string CanFramePreviewAdmin = "canFramePreviewAdmin";

    /// <summary>The state of the latest publish: <c>PublishState</c>.</summary>
    public const string PublishState = "publishState";

    /// <summary>The state of the latest deployment to the preview: <c>PreviewState</c>.</summary>
    public const string PreviewState = "previewState";

    /// <summary>The version the publish button would publish, null when there is none: <c>PublishVersion</c>.</summary>
    public const string PublishVersion = "publishVersion";

    /// <summary>The version on the preview now, null when there is none: <c>PreviewVersion</c>.</summary>
    public const string PreviewVersion = "previewVersion";

    /// <summary>The release on the preview now, which the preview's selection names, null when there is none: <c>PreviewRelease</c>.</summary>
    public const string PreviewRelease = "previewRelease";
}
