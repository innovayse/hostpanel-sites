using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// An upstream call that did not succeed: the service's error code (its body's <c>type</c>, else <c>HTTP_{status}</c>)
/// and status, or a timeout. The message names the service and the code only: never the body, the address or the key.
/// For the log, <see cref="Origin"/> also says, when the call never got an answer, why: never where.
/// </summary>
internal sealed class UpstreamException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="UpstreamException"/> class.</summary>
    /// <param name="service">The service, for the message.</param>
    /// <param name="code">The error code.</param>
    /// <param name="status">The HTTP status, or 0 when none came back.</param>
    /// <param name="isTimeout">Whether the call ran out of time.</param>
    /// <param name="reason">Why no answer came, as the names of the failure kinds (never a message), or null.</param>
    public UpstreamException(string service, string code, int status, bool isTimeout = false, string? reason = null)
        : base(isTimeout
            ? string.Create(CultureInfo.InvariantCulture, $"{service} did not answer in time.")
            : string.Create(CultureInfo.InvariantCulture, $"{service} answered {status} {code}."))
    {
        Code = code;
        Status = status;
        IsTimeout = isTimeout;
        Origin = reason is null ? service : string.Create(CultureInfo.InvariantCulture, $"{service} ({reason})");
    }

    /// <summary>Gets the service's error code.</summary>
    public string Code { get; }

    /// <summary>Gets the HTTP status, or 0 when none came back.</summary>
    public int Status { get; }

    /// <summary>Gets a value indicating whether the call ran out of time.</summary>
    public bool IsTimeout { get; }

    /// <summary>Gets which upstream failed, for the log: its name and, when no answer came, the failure kinds. Never an address, a path or a key.</summary>
    public string Origin { get; }
}
