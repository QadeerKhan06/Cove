using Cove.Core.Contracts;

namespace Cove.Cli;

/// <summary>Runs one job through the job service and prints its progress and result.</summary>
internal static class ConsoleJob
{
    /// <summary>Exit codes, so scripts can tell what happened.</summary>
    public const int Succeeded = 0;
    public const int Failed = 1;
    public const int Cancelled = 130; // the usual code for "stopped with Ctrl+C"

    public static async Task<int> RunAsync(IJobService jobs, IEventBus bus, Job job)
    {
        var ended = new TaskCompletionSource<CoveEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        Guid jobId = Guid.Empty;
        var progress = new ProgressLine();

        // Subscribed before Start, so no event is missed. The bus and job service are new for each run
        // of cove-cli and hold this one job only, so every job event here belongs to it.
        using var subscription = bus.SubscribeAll(e =>
        {
            if (e.Data is JobProgress p)
            {
                progress.Show(p.Percent);
            }
            else if (e.Data is JobResult)
            {
                ended.TrySetResult(e);
            }
        });

        // Ctrl+C cancels the job instead of killing the program, so partial files get cleaned up.
        ConsoleCancelEventHandler onCtrlC = (_, e) =>
        {
            e.Cancel = true;
            Console.Error.WriteLine();
            Console.Error.WriteLine("Cancelling...");
            jobs.Cancel(jobId);
        };
        Console.CancelKeyPress += onCtrlC;
        try
        {
            jobId = jobs.Start(job);
            CoveEvent end = await ended.Task;
            progress.Finish();
            return Print(end);
        }
        finally
        {
            Console.CancelKeyPress -= onCtrlC;
        }
    }

    private static int Print(CoveEvent end)
    {
        var result = end.GetData<JobResult>();
        switch (end.Type)
        {
            case JobEventTypes.Completed:
                Console.WriteLine(end.Message);
                foreach (string path in result?.OutputPaths ?? [])
                {
                    Console.WriteLine($"  {path}");
                }

                if (result?.Link is { } link)
                {
                    Console.WriteLine($"  Link: {link}");
                }

                if (result?.CopiedText is { } text)
                {
                    Console.WriteLine("  Text:");
                    Console.WriteLine(text);
                }

                return Succeeded;

            case JobEventTypes.Cancelled:
                Console.WriteLine("Cancelled. Nothing was saved.");
                return Cancelled;

            default:
                Console.WriteLine(end.Message ?? "The job failed.");
                return Failed;
        }
    }

    // One updating line ("Working... 42%") in a terminal; plain lines every 10% when output is redirected.
    private sealed class ProgressLine
    {
        private const int RedirectedStep = 10;
        private readonly object _gate = new();
        private int _lastShown = -1;
        private bool _onLine;

        public void Show(double percent)
        {
            int whole = (int)percent;
            lock (_gate)
            {
                if (Console.IsOutputRedirected)
                {
                    if (whole / RedirectedStep == _lastShown / RedirectedStep)
                    {
                        return;
                    }

                    Console.WriteLine($"Working... {whole}%");
                }
                else
                {
                    Console.Write($"\rWorking... {whole,3}%");
                    _onLine = true;
                }

                _lastShown = whole;
            }
        }

        public void Finish()
        {
            lock (_gate)
            {
                if (_onLine)
                {
                    Console.WriteLine();
                    _onLine = false;
                }
            }
        }
    }
}
