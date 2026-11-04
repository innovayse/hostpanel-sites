namespace Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

/// <summary>A refusal before the stream began.</summary>
/// <param name="Code">The error code.</param>
/// <param name="Status">The HTTP status.</param>
/// <param name="Message">A sentence naming the code only.</param>
internal sealed record ChatFailure(string Code, int Status, string Message);
