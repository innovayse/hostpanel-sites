namespace Innovayse.Hostpanel.Plugins.Sites.Application.Endpoints.Constants;

/// <summary>The reasons the AI service ends a turn with that the plugin acts on.</summary>
internal static class AiStopReasons
{
    /// <summary>The turn stopped part way: the credits left do not cover its next step.</summary>
    public const string CreditsExhausted = "credits_exhausted";
}
