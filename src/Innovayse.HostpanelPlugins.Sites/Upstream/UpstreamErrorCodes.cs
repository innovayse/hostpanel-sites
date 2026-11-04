namespace Innovayse.HostpanelPlugins.Sites.Upstream;

/// <summary>
/// The codes the plugin itself gives an upstream call that failed without the service naming a code: the service did
/// not answer, answered too late, too much or something that is not its contract.
/// </summary>
internal static class UpstreamErrorCodes
{
    /// <summary>The call did not complete within the endpoint's time limit.</summary>
    public const string Timeout = "TIMEOUT";

    /// <summary>The service could not be reached at all.</summary>
    public const string Unreachable = "UNREACHABLE";

    /// <summary>The answer is not the JSON or event stream the contract promises, or is missing.</summary>
    public const string MalformedResponse = "MALFORMED_RESPONSE";

    /// <summary>The answer is larger than <see cref="UpstreamLimits.MaxResponseBytes"/>.</summary>
    public const string ResponseTooLarge = "RESPONSE_TOO_LARGE";

    /// <summary>A chat stream sent nothing, not even a comment, for longer than the endpoint's time limit.</summary>
    public const string StreamIdle = "STREAM_IDLE_TIMEOUT";

    /// <summary>A chat stream line or frame is larger than the limits in <see cref="UpstreamLimits"/>.</summary>
    public const string StreamFrameTooLarge = "STREAM_FRAME_TOO_LARGE";

    /// <summary>The prefix of the code built from a refusal's status, e.g. <c>HTTP_502</c>.</summary>
    public const string HttpStatusPrefix = "HTTP_";
}
