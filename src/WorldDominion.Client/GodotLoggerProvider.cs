using System.Globalization;
using Godot;
using Microsoft.Extensions.Logging;

namespace WorldDominion.Client;

/// <summary>Writes log entries to the Godot output, which Godot also stores under <c>user://logs</c>.</summary>
internal sealed class GodotLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new GodotLogger(categoryName);

    public void Dispose()
    {
    }

    private sealed class GodotLogger(string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var timestamp = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            var line = $"{timestamp} {logLevel} {category}[{eventId.Id}] {formatter(state, exception)}";
            if (exception is not null)
            {
                line += $"\n{exception}";
            }

            if (logLevel >= LogLevel.Error)
            {
                GD.PrintErr(line);
            }
            else
            {
                GD.Print(line);
            }
        }
    }
}
