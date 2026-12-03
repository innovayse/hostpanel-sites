using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>The body of <c>POST .../{environment}/prepare</c>: the database the host created for one environment.</summary>
/// <param name="DatabaseHost">The database host, as the host reports it.</param>
/// <param name="DatabasePort">The database port.</param>
/// <param name="DatabaseName">The database name.</param>
/// <param name="DatabaseUser">The database user.</param>
/// <param name="DatabasePassword">The password; handed on once, kept nowhere by the plugin and never printed.</param>
/// <param name="PhpCliPath">The PHP command line binary of the website's version, as the host reports it, or null when it reports none.</param>
internal sealed record PrepareBody(string DatabaseHost, int DatabasePort, string DatabaseName, string DatabaseUser, string DatabasePassword, string? PhpCliPath)
{
    /// <summary>Describes the database without its password, so a log line or exception can never carry it.</summary>
    /// <returns>The address, e.g. <c>user@host:3306/name</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{DatabaseUser}@{DatabaseHost}:{DatabasePort}/{DatabaseName}");
}
