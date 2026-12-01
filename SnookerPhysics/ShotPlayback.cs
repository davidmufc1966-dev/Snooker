namespace SnookerPhysics;

/// <summary>
/// A complete shot, worked out once and kept. Make one with <see cref="Simulation.Record"/>.
///
/// Internally it remembers every ball's state at each moment something changed direction
/// (a collision, a bounce or a pot). Between those moments each ball follows the exact
/// formulas in <see cref="BallPhysics"/>, so finding the balls at any time is quick.
/// </summary>
public sealed class ShotPlayback
{
    private readonly List<(double Time, BallState[] Balls)> _snapshots;
    private readonly BallState[] _start;
    private readonly BallState[] _end;

    internal ShotPlayback(
        Table table,
        BallState[] start,
        List<(double Time, BallState[] Balls)> snapshots,
        IReadOnlyList<ShotEvent> events,
        BallState[] end,
        double travelDuration,
        double duration)
    {
        Table = table;
        _start = start;
        _snapshots = snapshots;
        _end = end;
        Events = events;
        TravelDuration = travelDuration;
        Duration = duration;
    }

    public Table Table { get; }

    /// <summary>Every ball the instant the shot began.</summary>
    public IReadOnlyList<BallState> StartBalls => _start;

    /// <summary>Every ball once everything has stopped.</summary>
    public IReadOnlyList<BallState> FinalBalls => _end;

    /// <summary>Everything that happened, in order (see <see cref="Simulation.Events"/>).</summary>
    public IReadOnlyList<ShotEvent> Events { get; }

    /// <summary>Seconds until the last ball stopped travelling. An animation can end here.</summary>
    public double TravelDuration { get; }

    /// <summary>Seconds until every ball was completely at rest, including any left-over side spin.</summary>
    public double Duration { get; }

    /// <summary>Every ball's state <paramref name="time"/> seconds into the shot.</summary>
    public BallState[] StateAt(double time)
    {
        if (double.IsNaN(time) || time < 0)
            throw new ArgumentOutOfRangeException(nameof(time), "Time must be zero or more.");

        // Find the latest moment of change that is not after the requested time.
        int low = 0, high = _snapshots.Count - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_snapshots[middle].Time <= time) low = middle; else high = middle - 1;
        }

        (double since, BallState[] then) = _snapshots[low];
        var balls = new BallState[then.Length];
        for (int i = 0; i < balls.Length; i++)
            balls[i] = BallPhysics.StateAt(then[i], time - since);

        return Simulation.WithExactSideSpin(balls, _start, time);
    }
}
