namespace Cove.Tests.TestSupport;

/// <summary>
/// A clock that only moves when a test calls <see cref="Advance"/>. Timers fire as it passes their
/// due time, repeating ones once per period, so timing rules can be tested without waiting.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _lock = new();
    private readonly List<ManualTimer> _timers = new();
    private DateTimeOffset _now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    /// <summary>How many timers are waiting to fire.</summary>
    public int ActiveTimerCount
    {
        get
        {
            lock (_lock)
            {
                return _timers.Count(timer => timer.IsActive);
            }
        }
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _now;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        lock (_lock)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    /// <summary>Moves the clock forward, firing each timer at every due time it passes, in order.</summary>
    public void Advance(TimeSpan time)
    {
        var end = GetUtcNow() + time;
        while (true)
        {
            ManualTimer? next;
            lock (_lock)
            {
                next = _timers.Where(timer => timer.IsActive && timer.DueAt <= end).MinBy(timer => timer.DueAt);
                if (next is null)
                {
                    _now = end;
                    return;
                }

                _now = next.DueAt;
            }

            // Outside the lock: the callback may create, change or dispose timers.
            next.Fire();
        }
    }

    private sealed class ManualTimer(ManualTimeProvider clock, TimerCallback callback, object? state) : ITimer
    {
        public DateTimeOffset DueAt { get; private set; }

        public bool IsActive { get; private set; }

        private TimeSpan Period { get; set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            IsActive = dueTime != Timeout.InfiniteTimeSpan;
            DueAt = clock.GetUtcNow() + (IsActive ? dueTime : TimeSpan.Zero);
            Period = period;
            return true;
        }

        public void Fire()
        {
            var repeats = Period > TimeSpan.Zero && Period != Timeout.InfiniteTimeSpan;
            if (repeats)
            {
                DueAt += Period;
            }
            else
            {
                IsActive = false;
            }

            callback(state);
        }

        public void Dispose() => IsActive = false;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
