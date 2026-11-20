namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>The AI service site tools the chat names to the client.</summary>
internal static class AiToolNames
{
    /// <summary>Reads the site's definition.</summary>
    public const string GetSiteDefinition = "get_site_definition";

    /// <summary>Reads one file of the site.</summary>
    public const string ReadFile = "read_file";

    /// <summary>Lists the site's files.</summary>
    public const string ListFiles = "list_files";

    /// <summary>Lists the blocks the site can use.</summary>
    public const string ListBlocks = "list_blocks";

    /// <summary>Reads the site's status.</summary>
    public const string GetStatus = "get_status";

    /// <summary>Writes one file of the site.</summary>
    public const string WriteFile = "write_file";

    /// <summary>Changes one value of the site definition.</summary>
    public const string SetSiteField = "set_site_field";

    /// <summary>Deletes one file of the site.</summary>
    public const string DeleteFile = "delete_file";

    /// <summary>Saves the changes as a version.</summary>
    public const string CommitVersion = "commit_version";

    /// <summary>Checks a version builds.</summary>
    public const string CheckVersion = "check_version";

    /// <summary>Puts a version on the preview address; the AI service still names the tool <c>deploy_stage</c>.</summary>
    public const string DeployPreview = "deploy_stage";
}
