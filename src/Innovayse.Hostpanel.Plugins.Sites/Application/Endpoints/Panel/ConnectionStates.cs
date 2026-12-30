namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Panel;

/// <summary>The states of the owner's connection as the admin overview reads them.</summary>
internal static class ConnectionStates
{
    /// <summary>Nothing connected and nothing being connected.</summary>
    public const string None = "none";

    /// <summary>A device session waits for the owner's approval.</summary>
    public const string Pending = "pending";

    /// <summary>Connected.</summary>
    public const string Connected = "connected";

    /// <summary>The owner refused the session.</summary>
    public const string Denied = "denied";

    /// <summary>The session ran out.</summary>
    public const string Expired = "expired";

    /// <summary>The approved account's prefix is not the one the sites here use, so nothing was connected.</summary>
    public const string PrefixConflict = "prefixConflict";

    /// <summary>Another organization approved while clients of the previous one still have credits; the owner decides.</summary>
    public const string SwitchConflict = "switchConflict";
}
