using Serilog.Core;
using Serilog.Events;

namespace Cove.Cli;

/// <summary>
/// Prints Cove's log messages to the terminal (stderr), so the reason a job failed is visible.
/// Written here instead of adding the Serilog.Sinks.Console package.
/// </summary>
internal sealed class ConsoleLogSink(bool verbose) : ILogEventSink
{
    public void Emit(LogEvent logEvent)
    {
        string level = logEvent.Level.ToString().ToLowerInvariant();
        Console.Error.WriteLine($"  [{level}] {logEvent.RenderMessage()}");
        if (logEvent.Exception is { } ex)
        {
            // Short form by default; the full stack trace only with --verbose.
            Console.Error.WriteLine(verbose ? $"    {ex}" : $"    {ex.GetType().Name}: {ex.Message}");
        }
    }
}
