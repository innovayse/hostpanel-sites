namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Panel;

/// <summary>The answer of one poll of a device session. The key is delivered once, with <see cref="Approved"/>.</summary>
/// <param name="Status"><c>pending</c>, <c>approved</c>, <c>denied</c> or <c>expired</c>.</param>
/// <param name="ApiKey">The panel's key, only with an approval; a secret.</param>
/// <param name="OwnerRefPrefix">The prefix the server chose for this panel's owner references, only with an approval.</param>
/// <param name="OrganizationName">The organization that approved, only with an approval.</param>
internal sealed record DeviceToken(string Status, string? ApiKey = null, string? OwnerRefPrefix = null, string? OrganizationName = null)
{
    /// <summary>The status of a session nobody answered yet.</summary>
    public const string Pending = "pending";

    /// <summary>The status of an approved session.</summary>
    public const string Approved = "approved";

    /// <summary>The status of a refused session.</summary>
    public const string Denied = "denied";

    /// <summary>The status of a session that ran out.</summary>
    public const string Expired = "expired";

    /// <summary>Describes the answer without its key.</summary>
    /// <returns>The status.</returns>
    public override string ToString() => Status;
}
