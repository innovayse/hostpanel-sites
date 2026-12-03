namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>The site statuses the plugin reads or answers.</summary>
internal static class SiteStatuses
{
    /// <summary>The status the site service reports for a site that is up.</summary>
    public const string Active = "Active";

    /// <summary>The status the plugin answers for a service without a site.</summary>
    public const string None = "none";

    /// <summary>The status the plugin answers while a site's creation is begun and not finished.</summary>
    public const string SettingUp = "settingUp";

    /// <summary>The status the plugin answers for a service of the client that holds no AI site (the site is built elsewhere).</summary>
    public const string Elsewhere = "elsewhere";

    /// <summary>The admin panel's status when the host bound no client to the admin call.</summary>
    public const string Unbound = "unbound";

    /// <summary>No publish has happened.</summary>
    public const string PublishNone = "none";

    /// <summary>A publish is under way.</summary>
    public const string PublishRunning = "running";

    /// <summary>The latest publish put its version live.</summary>
    public const string PublishDone = "done";

    /// <summary>The latest publish did not put its version live.</summary>
    public const string PublishFailed = "failed";
}
