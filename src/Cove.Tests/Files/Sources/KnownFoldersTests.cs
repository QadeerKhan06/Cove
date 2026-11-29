using System.Collections.Concurrent;
using Cove.Files.Sources;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.Files.Sources;

public sealed class KnownFoldersTests : IDisposable
{
    private readonly CapturingSink _logSink = new();
    private readonly Logger _logger;

    public KnownFoldersTests()
    {
        _logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_logSink).CreateLogger();
    }

    public void Dispose() => _logger.Dispose();

    [Fact]
    public void Find_ReturnsTheFirstWayThatWorks_WithoutTryingTheRest()
    {
        var triedSecond = false;

        var folder = KnownFolders.Find(
            "Downloads",
            [("first", () => @"D:\OneDrive\Downloads"), ("second", () => { triedSecond = true; return @"C:\Other"; })],
            () => @"C:\Users\Test\Downloads",
            _logger);

        Assert.Equal(@"D:\OneDrive\Downloads", folder);
        Assert.False(triedSecond);
    }

    [Fact]
    public void Find_SkipsWaysThatThrowOrFindNothing_InOrder()
    {
        var folder = KnownFolders.Find(
            "Downloads",
            [
                ("throws", () => throw new UnauthorizedAccessException()),
                ("finds nothing", () => null),
                ("finds an empty name", () => "  "),
                ("works", () => @"E:\Downloads"),
            ],
            () => @"C:\Users\Test\Downloads",
            _logger);

        Assert.Equal(@"E:\Downloads", folder);
        Assert.DoesNotContain(_logSink.Events, e => e.Level >= LogEventLevel.Warning);
    }

    [Fact]
    public void Find_UsesTheUsualLocation_WithAWarning_WhenNothingWorks()
    {
        var folder = KnownFolders.Find(
            "Downloads",
            [("throws", () => throw new InvalidOperationException()), ("finds nothing", () => null)],
            () => @"C:\Users\Test\Downloads",
            _logger);

        Assert.Equal(@"C:\Users\Test\Downloads", folder);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Warning);
    }

    [Fact]
    public void Find_KeepsThePathOutOfLogsBelowDebug()
    {
        KnownFolders.Find("Downloads", [("works", () => @"D:\Secret\Downloads")], () => @"C:\Unused", _logger);

        // CLAUDE.md 10.3: file paths only in Debug logs.
        Assert.DoesNotContain(
            _logSink.Events,
            e => e.Level > LogEventLevel.Debug && e.RenderMessage().Contains("Secret", StringComparison.Ordinal));
    }

    /// <summary>Keeps every log event in memory so tests can check what was logged.</summary>
    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
