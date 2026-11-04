namespace Innovayse.Hostpanel.Plugins.Sites.Application.Settings;

/// <summary>The outcome of reading the settings: the settings, or the first field that is missing or wrong.</summary>
/// <param name="Settings">The settings, or null.</param>
/// <param name="InvalidField">The field at fault, or null.</param>
internal sealed record SettingsRead(PluginSettings? Settings, string? InvalidField)
{
    /// <summary>Names the field at fault, never its value.</summary>
    /// <returns>A short description.</returns>
    public override string ToString() => InvalidField is null ? "settings valid" : $"setting '{InvalidField}' is missing or invalid";
}
