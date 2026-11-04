namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>A refusal before the stream began.</summary>
/// <param name="Code">The error code innovayse-ai answered with, or one of <see cref="UpstreamErrorCodes"/>.</param>
/// <param name="Status">The HTTP status, or 0 when none came back.</param>
/// <param name="Message">A sentence naming the service and the code only, never the body.</param>
internal sealed record ChatFailure(string Code, int Status, string Message);
