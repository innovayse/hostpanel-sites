namespace Innovayse.Hostpanel.Plugins.Sites.Tests.Fixtures;

/// <summary>
/// A clock that only moves when a test moves it: <see cref="Advance"/> adds to the time and fires, on the calling thread,
/// every timer (and so every <see cref="CancellationTokenSource"/> time limit) that came due. A test of a time limit
/// then depends on no real delay, so a slow or loaded machine cannot change its outcome.
/// </summary>
public sealed class ManualTimeProvider : TimeProvider
{
    /// <summary>Guards the time and the timers, which a reader thread and the test thread both touch.</summary>
    private readonly object _gate = new();

    /// <summary>The timers still waiting to fire.</summary>
    private readonly List<ManualTimer> _timers = [];

    /// <summary>The time the clock shows now.</summary>
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Gets how far the clock has been moved since it was created.</summary>
    public TimeSpan Elapsed
    {
        get
        {
            lock (_gate)
            {
                return _now - new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            }
        }
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Moves the clock forward and fires every timer that came due, in due order.</summary>
    /// <param name="by">How far to move it.</param>
    public void Advance(TimeSpan by)
    {
        List<ManualTimer> due;
        lock (_gate)
        {
            _now += by;
            due = _timers.Where(t => t.Due <= _now).OrderBy(t => t.Due).ToList();
            foreach (var timer in due)
            {
                timer.Fired();
            }
        }

        // Callbacks run outside the lock: a cancellation callback may take other locks of its own.
        foreach (var timer in due)
        {
            timer.Run();
        }
    }

    /// <summary>One timer of the manual clock.</summary>
    private sealed class ManualTimer : ITimer
    {
        /// <summary>The clock the timer belongs to.</summary>
        private readonly ManualTimeProvider _owner;

        /// <summary>What to call when the timer fires.</summary>
        private readonly TimerCallback _callback;

        /// <summary>The state handed to the callback.</summary>
        private readonly object? _state;

        /// <summary>Initializes a new instance of the <see cref="ManualTimer"/> class.</summary>
        /// <param name="owner">The clock the timer belongs to.</param>
        /// <param name="callback">What to call when the timer fires.</param>
        /// <param name="state">The state handed to the callback.</param>
        public ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
        }

        /// <summary>Gets the time the timer fires at.</summary>
        public DateTimeOffset Due { get; private set; }

        /// <inheritdoc />
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_owner._gate)
            {
                _owner._timers.Remove(this);
                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    return true;
                }

                Due = _owner._now + dueTime;
                _owner._timers.Add(this);
                return true;
            }
        }

        /// <summary>Marks the timer as fired: a one-shot timer leaves the clock. The caller holds the clock's lock.</summary>
        public void Fired()
        {
            _owner._timers.Remove(this);
        }

        /// <summary>Calls the timer's callback.</summary>
        public void Run()
        {
            _callback(_state);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            lock (_owner._gate)
            {
                _owner._timers.Remove(this);
            }
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
