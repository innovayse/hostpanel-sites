using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;

// Design: the stream is read in bounded chunks, never with StreamReader.ReadLineAsync, which buffers a line of any
// length; each read is held to the idle limit, so a service that stops talking ends the turn instead of holding the
// host's request open. Every limit ends the turn the way the AI service ends one, with an error frame and a done frame,
// so the chat block shows a sentence and the reader of the frames needs no second path.
namespace Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

/// <summary>
/// Reads <c>text/event-stream</c>: <c>event:</c> and <c>data:</c> lines up to a blank line make a frame; comments
/// (<c>:</c>) and frames whose data is not JSON are skipped. Lines are read as they arrive, so a frame split across reads
/// is put back together and nothing waits for the whole reply. A silence longer than the idle limit, a line longer than
/// <see cref="UpstreamLimits.MaxStreamLineBytes"/> or a frame larger than <see cref="UpstreamLimits.MaxStreamFrameChars"/>
/// ends the stream with an <c>error</c> frame carrying a code from <see cref="UpstreamErrorCodes"/>, then <c>done</c>.
/// </summary>
internal static class SseReader
{
    /// <summary>The field that names a frame's event.</summary>
    private const string EventField = "event:";

    /// <summary>The field that carries a line of a frame's data.</summary>
    private const string DataField = "data:";

    /// <summary>The first character of a comment line, which the AI service sends as a keepalive.</summary>
    private const char CommentMarker = ':';

    /// <summary>The byte order mark a stream may open with; it is not part of the first line.</summary>
    private const char ByteOrderMark = '﻿';

    /// <summary>The event of the frame that reports why the reader ended the stream.</summary>
    private const string ErrorEvent = "error";

    /// <summary>The event of the frame that ends a turn.</summary>
    private const string DoneEvent = "done";

    /// <summary>The data of the done frame.</summary>
    private const string EmptyObject = "{}";

    /// <summary>The line feed byte.</summary>
    private const byte LineFeed = (byte)'\n';

    /// <summary>The carriage return byte; alone or before a line feed it also ends a line.</summary>
    private const byte CarriageReturn = (byte)'\r';

    /// <summary>Reads the frames of a stream.</summary>
    /// <param name="stream">The response stream.</param>
    /// <param name="idleLimit">The longest wait for any byte, comments included, before the stream is ended.</param>
    /// <param name="time">The clock the idle limit runs on; a test hands in a manual one so no real time decides the outcome.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The frames, as they complete.</returns>
    public static async IAsyncEnumerable<SseFrame> ReadAsync(
        Stream stream, TimeSpan idleLimit, TimeProvider time, [EnumeratorCancellation] CancellationToken ct)
    {
        var chunk = new byte[UpstreamLimits.ReadChunkBytes];
        using var line = new MemoryStream();
        var frame = new FrameBuilder();
        var afterCarriageReturn = false;
        var firstLine = true;
        string? failure = null;
        while (failure is null)
        {
            var read = await ReadWithinAsync(stream, chunk, idleLimit, time, ct);
            if (read is null)
            {
                failure = UpstreamErrorCodes.StreamIdle;
                break;
            }

            if (read == 0)
            {
                // The last line may end without a newline; it still counts, as it did for a line reader.
                if (line.Length > 0 && !frame.Add(TakeLine(line, ref firstLine)))
                {
                    failure = UpstreamErrorCodes.StreamFrameTooLarge;
                    break;
                }

                if (frame.Complete() is { } last)
                {
                    yield return last;
                }

                yield break;
            }

            for (var i = 0; i < read && failure is null; i++)
            {
                var b = chunk[i];
                if (b == LineFeed && afterCarriageReturn)
                {
                    // The second half of a CRLF: the line already ended at the CR.
                    afterCarriageReturn = false;
                    continue;
                }

                afterCarriageReturn = b == CarriageReturn;
                if (b != LineFeed && b != CarriageReturn)
                {
                    if (line.Length >= UpstreamLimits.MaxStreamLineBytes)
                    {
                        failure = UpstreamErrorCodes.StreamFrameTooLarge;
                        break;
                    }

                    line.WriteByte(b);
                    continue;
                }

                var text = TakeLine(line, ref firstLine);
                if (text.Length == 0)
                {
                    if (frame.Complete() is { } complete)
                    {
                        yield return complete;
                    }
                }
                else if (!frame.Add(text))
                {
                    failure = UpstreamErrorCodes.StreamFrameTooLarge;
                }
            }
        }

        var error = JsonSerializer.SerializeToElement(new SseErrorData(failure), UpstreamClient.Json);
        yield return new SseFrame(ErrorEvent, error);
        using var done = JsonDocument.Parse(EmptyObject);
        yield return new SseFrame(DoneEvent, done.RootElement.Clone());
    }

    /// <summary>One read, held to the idle limit.</summary>
    /// <param name="stream">The response stream.</param>
    /// <param name="chunk">Where the bytes go.</param>
    /// <param name="idleLimit">The longest wait.</param>
    /// <param name="time">The clock the limit runs on.</param>
    /// <param name="ct">The caller's cancellation token; its cancellation propagates.</param>
    /// <returns>The bytes read (0 at the end), or null when the limit passed first.</returns>
    private static async Task<int?> ReadWithinAsync(
        Stream stream, byte[] chunk, TimeSpan idleLimit, TimeProvider time, CancellationToken ct)
    {
        // The limit is its own source on the given clock (a linked source cannot take one), joined to the caller's token.
        using var limit = new CancellationTokenSource(idleLimit, time);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct, limit.Token);
        try
        {
            return await stream.ReadAsync(chunk, idle.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>Decodes and clears the line read so far.</summary>
    /// <param name="line">The line's bytes.</param>
    /// <param name="firstLine">Whether this is the stream's first line; cleared here.</param>
    /// <returns>The line, without its terminator or a leading byte order mark.</returns>
    private static string TakeLine(MemoryStream line, ref bool firstLine)
    {
        var text = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
        line.SetLength(0);
        if (firstLine)
        {
            firstLine = false;
            text = text.TrimStart(ByteOrderMark);
        }

        return text;
    }

    /// <summary>The event name and data of the frame being read.</summary>
    private sealed class FrameBuilder
    {
        /// <summary>The data lines so far, joined by newlines.</summary>
        private readonly StringBuilder _data = new();

        /// <summary>The event name, or null until an <c>event:</c> line came.</summary>
        private string? _name;

        /// <summary>Takes one non-empty line of the frame.</summary>
        /// <param name="line">The line.</param>
        /// <returns>False when the frame's data passed <see cref="UpstreamLimits.MaxStreamFrameChars"/>.</returns>
        public bool Add(string line)
        {
            if (line[0] == CommentMarker)
            {
                return true;
            }

            if (line.StartsWith(EventField, StringComparison.Ordinal))
            {
                _name = line[EventField.Length..].Trim();
            }
            else if (line.StartsWith(DataField, StringComparison.Ordinal))
            {
                if (_data.Length > 0)
                {
                    _data.Append('\n');
                }

                _data.Append(line[DataField.Length..].TrimStart());
            }

            return _data.Length <= UpstreamLimits.MaxStreamFrameChars;
        }

        /// <summary>Ends the frame: its parsed form, or null when it has no name, no data or data that is not JSON.</summary>
        /// <returns>The frame, or null.</returns>
        public SseFrame? Complete()
        {
            var name = _name;
            var data = _data.ToString();
            _name = null;
            _data.Clear();
            if (string.IsNullOrEmpty(name) || data.Length == 0)
            {
                return null;
            }

            try
            {
                using var document = JsonDocument.Parse(data);
                return UpstreamVocabulary.Frame(new SseFrame(name, document.RootElement.Clone()));
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
