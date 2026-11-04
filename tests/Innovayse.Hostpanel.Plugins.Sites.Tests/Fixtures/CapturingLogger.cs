using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>A logger that keeps every line it was given, formatted, for leak checks.</summary>
public sealed class CapturingLogger
{
    /// <summary>Every formatted line logged, with its exception, in order.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>A logger for one category that writes into this capture.</summary>
    /// <typeparam name="T">The category the logger is for.</typeparam>
    /// <returns>The logger.</returns>
    public ILogger<T> For<T>() => new Logger<T>(this);

    /// <summary>A logger for one category that writes every formatted line into its capture.</summary>
    /// <typeparam name="T">The category the logger is for.</typeparam>
    /// <param name="owner">The capture every line is added to.</param>
    private sealed class Logger<T>(CapturingLogger owner) : ILogger<T>
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            owner.Lines.Add($"{formatter(state, exception)} {exception}");
        }
    }
}
