using System.Text;
using Innovayse.Hostpanel.Plugins.Sites.Application.Upstream;
using Innovayse.Hostpanel.Plugins.Sites.Domain;
using Innovayse.Hostpanel.Plugins.Sites.Infrastructure.Upstream;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Infrastructure.Upstream;

/// <summary><see cref="SseReader"/>: frames, line endings, and the limits that end a stream.</summary>
public sealed class SseReaderTests
{
    /// <summary>An idle limit long enough that no test meets it by accident.</summary>
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(10);

    /// <summary>Reads every frame of a stream.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="idle">The idle limit.</param>
    /// <returns>The frames.</returns>
    private static async Task<List<SseFrame>> ReadAllAsync(Stream stream, TimeSpan idle)
    {
        var frames = new List<SseFrame>();
        await foreach (var frame in SseReader.ReadAsync(stream, idle, TimeProvider.System, CancellationToken.None))
        {
            frames.Add(frame);
        }

        return frames;
    }

    /// <summary>The reader's own end of a stream: an error frame with the code, then done.</summary>
    /// <param name="frames">The frames read.</param>
    /// <param name="code">The expected code.</param>
    private static void ShouldEndWith(List<SseFrame> frames, string code)
    {
        frames.Select(f => f.Event).TakeLast(2).Should().Equal("error", "done");
        frames[^2].Data.GetProperty("code").GetString().Should().Be(code);
    }

    /// <summary>CRLF and CR line endings, a byte order mark and a last frame with no blank line all read.</summary>
    [Fact]
    public async Task Crlf_cr_a_byte_order_mark_and_an_unterminated_last_frame_all_read()
    {
        var text = "﻿event: a\r\ndata: {\"n\":1}\r\n\r\nevent: b\rdata: {\"n\":2}\r\revent: c\ndata: {\"n\":3}";
        var frames = await ReadAllAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)), Generous);

        frames.Select(f => f.Event).Should().Equal("a", "b", "c");
        frames[2].Data.GetProperty("n").GetInt32().Should().Be(3);
    }

    /// <summary>A stream that falls silent past the idle limit ends with a coded error and done.</summary>
    [Fact]
    public async Task A_silent_stream_ends_with_a_coded_error_and_done()
    {
        var frames = await ReadAllAsync(new SilentAfterStream(Encoding.UTF8.GetBytes("event: a\ndata: {}\n\n")), TimeSpan.FromMilliseconds(100));

        frames.Select(f => f.Event).Should().Equal("a", "error", "done");
        ShouldEndWith(frames, UpstreamErrorCodes.StreamIdle);
    }

    /// <summary>A line longer than the line limit ends the stream with a coded error.</summary>
    [Fact]
    public async Task A_line_over_the_limit_ends_the_stream()
    {
        var text = "data: " + new string('x', UpstreamLimits.MaxStreamLineBytes) + "\n\n";

        var frames = await ReadAllAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)), Generous);

        frames.Should().HaveCount(2);
        ShouldEndWith(frames, UpstreamErrorCodes.StreamFrameTooLarge);
    }

    /// <summary>A frame whose data lines together pass the frame limit ends the stream with a coded error.</summary>
    [Fact]
    public async Task A_frame_over_the_limit_ends_the_stream()
    {
        var line = "data: " + new string('x', 60 * 1024) + "\n";
        var text = "event: big\n" + string.Concat(Enumerable.Repeat(line, (UpstreamLimits.MaxStreamFrameChars / (60 * 1024)) + 1)) + "\n";

        var frames = await ReadAllAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)), Generous);

        frames.Should().HaveCount(2);
        ShouldEndWith(frames, UpstreamErrorCodes.StreamFrameTooLarge);
    }

    /// <summary>Hands out its bytes, then waits for ever, as a service that stops talking does.</summary>
    /// <param name="data">The bytes before the silence.</param>
    private sealed class SilentAfterStream(byte[] data) : MemoryStream(data)
    {
        /// <inheritdoc />
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            if (read > 0)
            {
                return read;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
