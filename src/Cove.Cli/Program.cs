using System.IO;
using Cove.Core.Contracts;
using Cove.Core.Events;
using Cove.Files.Convert;
using Cove.Files.Jobs;
using Serilog;
using Serilog.Events;

namespace Cove.Cli;

/// <summary>
/// cove-cli (card F-04): runs Cove's file jobs from the terminal, without opening Cove.
/// Uses the same JobService and runners as the app, so what works here works in the Files panel.
/// </summary>
internal static class Program
{
    private const int UsageError = 2;

    // Which card adds each job kind that has no runner yet.
    private static readonly Dictionary<JobKind, string> ComingIn = new()
    {
        [JobKind.Compress] = "F-11 (video) and F-12 (images)",
        [JobKind.Upload] = "F-16",
        [JobKind.CopyText] = "F-14",
    };

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "help" or "--help" or "-h" or "/?")
        {
            PrintHelp();
            return args.Length == 0 ? UsageError : ConsoleJob.Succeeded;
        }

        CliCommand command;
        try
        {
            command = CliArguments.Parse(args);
            CheckFilesExist(command.Files);
            if (command.Kind == JobKind.Convert)
            {
                // Checks --to, --quality etc. now, so a typo is a clear usage error rather than a failed job.
                ConvertOptions.Parse(command.Options);
            }
        }
        catch (ArgumentException ex)
        {
            // .NET adds " (Parameter 'options')" to the message; that means nothing to someone at a terminal.
            string message = ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", "");
            Console.Error.WriteLine(message);
            Console.Error.WriteLine("Run 'cove-cli help' to see how to use it.");
            return UsageError;
        }

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(command.Verbose ? LogEventLevel.Debug : LogEventLevel.Warning)
            .WriteTo.Sink(new ConsoleLogSink(command.Verbose))
            .CreateLogger();
        try
        {
            // Add a new runner here when its card lands (e.g. F-12 compress images).
            IJobRunner[] runners = [new ConvertJobRunner([new ImageConverter()])];
            if (!runners.Any(r => r.Kind == command.Kind))
            {
                Console.Error.WriteLine($"'{command.Name}' isn't available yet. It comes with card {ComingIn[command.Kind]}.");
                return ConsoleJob.Failed;
            }

            var bus = new EventBus(new InlineSynchronizationContext());
            var jobs = new JobService(bus, runners);
            var job = new Job(command.Kind, command.Files, command.Options);
            return await ConsoleJob.RunAsync(jobs, bus, job);
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    private static void CheckFilesExist(IReadOnlyList<string> files)
    {
        foreach (string file in files)
        {
            if (!File.Exists(file))
            {
                throw new ArgumentException($"File not found: {file}");
            }
        }
    }

    private static void PrintHelp() => Console.WriteLine(
        """
        cove-cli: try Cove's file actions from the terminal.

        Usage:
          cove-cli convert <file>... --to <format> [--quality 1-100] [--max-width N] [--max-height N]
          cove-cli compress <file>... [--option key=value]   (coming with F-11, F-12)
          cove-cli upload <file>...                          (coming with F-16)
          cove-cli text <file>...                            (coming with F-14)

        Options:
          --to <format>         png, jpg, webp, ico or pdf
          --quality <n>         1 (smallest) to 100 (best), for jpg and webp. Default 85
          --max-width <n>       shrink to at most this many pixels wide
          --max-height <n>      shrink to at most this many pixels tall
          --option key=value    pass any job option directly
          -v, --verbose         show debug logs and full error details

        Output goes next to each original with a new name; originals are never changed.
        Press Ctrl+C to cancel: nothing is saved.

        Exit codes: 0 done, 1 failed, 2 wrong arguments, 130 cancelled.

        Example:
          cove-cli convert C:\Temp\photo.heic --to jpg --quality 70

        Tip: copy tests/samples somewhere else first; output lands next to the input.
        """);
}
