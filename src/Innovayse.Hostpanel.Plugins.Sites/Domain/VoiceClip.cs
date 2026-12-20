namespace Innovayse.Hostpanel.Plugins.Sites.Domain;

/// <summary>A clip recorded at the builder chat's microphone, on its way to speech recognition.</summary>
/// <param name="Audio">The recording's bytes.</param>
/// <param name="MediaType">Its media type without parameters, one of <see cref="MediaTypes"/>.</param>
internal sealed record VoiceClip(byte[] Audio, string MediaType)
{
    /// <summary>The largest clip, in bytes: about two minutes of Opus, and under the host's 1 MiB body cap once in base64.</summary>
    public const int MaxBytes = 700 * 1024;

    /// <summary>How long recognition may take: a large model on a CPU needs half a minute and more per clip.</summary>
    public static readonly TimeSpan TranscriptionLimit = TimeSpan.FromSeconds(180);

    /// <summary>The containers a browser records in, which the speech service reads, each with the file name it goes under.</summary>
    public static readonly IReadOnlyDictionary<string, string> MediaTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["audio/webm"] = "voice.webm",
        ["audio/ogg"] = "voice.ogg",
        ["audio/mp4"] = "voice.m4a",
    };

    /// <summary>Gets the file name the clip is sent under.</summary>
    public string FileName => MediaTypes[MediaType];

    /// <summary>
    /// The spoken language to name to speech recognition: the two- or three-letter base of a language tag
    /// (<c>ru-RU</c> → <c>ru</c>), lower case.
    /// </summary>
    /// <param name="language">The reader's language tag.</param>
    /// <returns>The code, or null when the tag is not a language code, so the model detects the language.</returns>
    public static string? SpokenLanguage(string? language)
    {
        var code = (language ?? string.Empty).Split('-', '_')[0].Trim().ToLowerInvariant();
        return code.Length is 2 or 3 && code.All(c => c is >= 'a' and <= 'z') ? code : null;
    }
}
