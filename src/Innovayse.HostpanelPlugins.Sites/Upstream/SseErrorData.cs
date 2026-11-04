namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>The data of the <c>error</c> frame the reader writes itself when it ends a chat stream.</summary>
/// <param name="Code">One of the stream codes in <see cref="UpstreamErrorCodes"/>.</param>
internal sealed record SseErrorData(string Code);
