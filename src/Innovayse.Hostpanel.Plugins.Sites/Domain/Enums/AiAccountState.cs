namespace Innovayse.Hostpanel.Plugins.Sites.Domain.Enums;

/// <summary>What is known about a client's AI account.</summary>
internal enum AiAccountState
{
    /// <summary>The client connected no key.</summary>
    NotConnected,

    /// <summary>A key is stored and the AI service takes it, or could not be asked just now.</summary>
    Connected,

    /// <summary>A key is stored, but the AI service refuses it: it was revoked, has expired or belongs to another owner.</summary>
    Refused,
}
