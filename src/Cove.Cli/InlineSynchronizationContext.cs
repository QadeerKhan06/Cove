namespace Cove.Cli;

/// <summary>
/// Stands in for the UI thread that <see cref="Cove.Core.Events.EventBus"/> expects. A console has no
/// UI thread, so this runs each event handler straight away on the thread that published it. That keeps
/// a job's events in order: progress lines never print after "Saved".
/// </summary>
internal sealed class InlineSynchronizationContext : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) => d(state);
}
