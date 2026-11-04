using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;

namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// Reads <c>text/event-stream</c>: <c>event:</c> and <c>data:</c> lines up to a blank line make a frame; comments
/// (<c>:</c>) and frames whose data is not JSON are skipped. Lines are read as they arrive, so a frame split across reads
/// is put back together and nothing waits for the whole reply.
/// </summary>
internal static class SseReader
{
    /// <summary>Reads the frames of a stream.</summary>
    /// <param name="stream">The response stream.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The frames, as they complete.</returns>
    public static async IAsyncEnumerable<SseFrame> ReadAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? name = null;
        var data = new StringBuilder();
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (line.Length == 0)
            {
                if (Frame(name, data) is { } frame)
                {
                    yield return frame;
                }

                name = null;
                data.Clear();
            }
            else if (line.StartsWith(':'))
            {
                continue;
            }
            else if (line.StartsWith("event:", StringComparison.Ordinal))
            {
                name = line["event:".Length..].Trim();
            }
            else if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                if (data.Length > 0)
                {
                    data.Append('\n');
                }

                data.Append(line["data:".Length..].TrimStart());
            }
        }

        if (Frame(name, data) is { } last)
        {
            yield return last;
        }
    }

    /// <summary>The frame of the lines read so far, or null when they make none.</summary>
    /// <param name="name">The event name.</param>
    /// <param name="data">The data.</param>
    /// <returns>The frame, or null.</returns>
    private static SseFrame? Frame(string? name, StringBuilder data)
    {
        if (string.IsNullOrEmpty(name) || data.Length == 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(data.ToString());
            return new SseFrame(name, document.RootElement.Clone());
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
