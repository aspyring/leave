using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Leave.Api.Tests;

/// <summary>
/// Collects application diagnostics in memory so tests can detect disclosure as well as missing
/// correlation.
/// </summary>
internal sealed class TestLogProvider : ILoggerProvider
{
    /// <summary>A thread-safe record shared by all logger categories in the fixture.</summary>
    public ConcurrentQueue<string> Messages { get; } = new();
    /// <summary>Creates a recorder for the common queue.</summary>
    /// <param name="categoryName">The requested logging category. Capture is not filtered here.</param>
    /// <returns>A logger that captures messages from this category.</returns>
    public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);
    /// <inheritdoc />
    public void Dispose() { }

    /// <summary>
    /// Captures formatted messages and exception text so a leaked exception cannot escape the assertions.
    /// </summary>
    /// <param name="messages">The fixture queue read by disclosure assertions.</param>
    private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => true;
        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => messages.Enqueue($"{formatter(state, exception)} {exception}");
    }
}
