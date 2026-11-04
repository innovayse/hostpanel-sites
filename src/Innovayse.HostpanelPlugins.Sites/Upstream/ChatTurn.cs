namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A started chat turn: the frames as they arrive, or the refusal that came instead.</summary>
/// <param name="Frames">The frames; null when refused.</param>
/// <param name="Failure">The refusal; null when streaming.</param>
internal sealed record ChatTurn(IAsyncEnumerable<SseFrame>? Frames, ChatFailure? Failure);
