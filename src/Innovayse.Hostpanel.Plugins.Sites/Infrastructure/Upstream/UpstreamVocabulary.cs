using System.Text.Json;
using System.Text.Json.Nodes;
using Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// The words the two services still use for the preview environment (their older name for it), turned into the plugin's own
/// at the edge, so nothing above Infrastructure carries them.
/// </summary>
internal static class UpstreamVocabulary
{
    /// <summary>The site service's error code for a publish of a version that is not the one live on the preview.</summary>
    private const string PublishPreviewNotVerifiedWire = "PUBLISH_STAGE_NOT_VERIFIED_CONFLICT";

    /// <summary>The AI service's tool that puts a version on the preview.</summary>
    private const string DeployPreviewToolWire = "deploy_stage";

    /// <summary>The member of a tool event that names the tool.</summary>
    private const string ToolMember = "tool";

    /// <summary>An error code of a service in the plugin's vocabulary.</summary>
    /// <param name="code">The code as the service wrote it.</param>
    /// <returns>The plugin's code; any code the plugin has no other name for is unchanged.</returns>
    public static string Code(string code) =>
        code == PublishPreviewNotVerifiedWire ? UpstreamCodes.PublishPreviewNotVerified : code;

    /// <summary>An AI event in the plugin's vocabulary: a tool it names under the service's older word is renamed.</summary>
    /// <param name="frame">The event as parsed.</param>
    /// <returns>The same event, or a copy naming the tool the plugin's way.</returns>
    public static SseFrame Frame(SseFrame frame)
    {
        if (frame.Data.ValueKind != JsonValueKind.Object
            || !frame.Data.TryGetProperty(ToolMember, out var tool)
            || tool.ValueKind != JsonValueKind.String
            || tool.GetString() != DeployPreviewToolWire
            || JsonNode.Parse(frame.Data.GetRawText()) is not JsonObject node)
        {
            return frame;
        }

        node[ToolMember] = AiToolNames.DeployPreview;
        return frame with { Data = JsonSerializer.SerializeToElement(node) };
    }
}
