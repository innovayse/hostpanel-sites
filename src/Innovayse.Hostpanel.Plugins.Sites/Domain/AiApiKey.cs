using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>
/// A client's own key of the AI service: <c>aik_</c> and 43 url-safe base64 characters. The value is a secret: it is sent
/// to the AI service in a header and stored only encrypted, and <see cref="ToString"/> never shows it.
/// </summary>
internal sealed class AiApiKey
{
    /// <summary>What every key starts with.</summary>
    private const string Prefix = "aik_";

    /// <summary>The length of a key, prefix included.</summary>
    private const int Length = 47;

    /// <summary>The characters of a key that may be shown to its owner, to tell keys apart.</summary>
    private const int DisplayLength = 12;

    /// <summary>Initializes a new instance of the <see cref="AiApiKey"/> class.</summary>
    /// <param name="value">A well-formed key.</param>
    private AiApiKey(string value)
    {
        Value = value;
    }

    /// <summary>Gets the whole key.</summary>
    public string Value { get; }

    /// <summary>Gets the first 12 characters, the only part of a key shown after it was stored.</summary>
    public string DisplayPrefix => Value[..DisplayLength];

    /// <summary>Reads a key as a client pastes it; surrounding white space is dropped.</summary>
    /// <param name="value">The pasted text, or null.</param>
    /// <param name="key">The key, when the text is one.</param>
    /// <returns>True for a well-formed key.</returns>
    public static bool TryParse(string? value, [NotNullWhen(true)] out AiApiKey? key)
    {
        var trimmed = value?.Trim();
        key = trimmed is { Length: Length }
            && trimmed.StartsWith(Prefix, StringComparison.Ordinal)
            && trimmed.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? new AiApiKey(trimmed)
                : null;
        return key is not null;
    }

    /// <summary>Describes the key without its secret part.</summary>
    /// <returns>The display prefix.</returns>
    public override string ToString() => $"{DisplayPrefix}...";
}
