namespace SnookerPhysics;

/// <summary>
/// One ball on a table with four cushions. This is the simple single-ball version from
/// step 2: it knows nothing about pockets or other balls. For the full game use
/// <see cref="Simulation"/>.
///
/// Between bounces the ball moves exactly as in <see cref="BallPhysics"/>. The moment it
/// reaches a cushion is worked out by formula (solving a quadratic equation), so there is
/// still no stepping forward in small time slices: we jump from bounce to bounce.
/// </summary>
public static class TablePhysics
{
    /// <summary>
    /// How bouncy the cushions are. 0.8 means the ball leaves a cushion with 80% of the
    /// speed it arrived with (measured straight into the cushion). A placeholder to tune later.
    /// </summary>
    public const double CushionRestitution = 0.8;

    // A ball that touches a cushion slower than this (0.1 mm per second) simply stops
    // moving into it rather than bouncing. This prevents endless microscopic bounces.
    private const double CaptureSpeed = 1e-4;

    // Speeds below this count as "not moving towards the cushion".
    private const double VelocityEpsilon = 1e-9;

    // A safety net: no real shot gets anywhere near this many bounces.
    private const int MaxSteps = 1_000_000;

    /// <summary>
    /// Given the ball's state at one moment, return its state <paramref name="time"/> seconds
    /// later, including any cushion bounces along the way.
    /// </summary>
    public static BallState StateAt(Table table, BallState start, double time)
    {
        if (double.IsNaN(time) || time < 0)
            throw new ArgumentOutOfRangeException(nameof(time), "Time must be zero or more.");
        return Run(table, start, time, null, out _);
    }

    /// <summary>Every cushion bounce in the shot, in order, from the strike until the ball stops.</summary>
    public static IReadOnlyList<CushionHit> CushionHits(Table table, BallState start)
    {
        var hits = new List<CushionHit>();
        Run(table, start, double.PositiveInfinity, hits, out _);
        return hits;
    }

    /// <summary>How long (seconds) until the ball is completely at rest, spin included.</summary>
    public static double TimeToRest(Table table, BallState start)
    {
        Run(table, start, double.PositiveInfinity, null, out double travelStopTime);
        double sideSpinTime = Math.Abs(start.AngularVelocity.Y) / BallPhysics.SideSpinDecay;
        return Math.Max(travelStopTime, sideSpinTime);
    }

    // ---- The engine: hop from event to event ----

    private static BallState Run(
        Table table, BallState start, double time, List<CushionHit>? hits, out double travelStopTime)
    {
        BallState end = RunTravel(table, start, time, hits, out travelStopTime);

        // Side spin is never changed by a bounce, so work it out in one go from the start
        // of the shot. (Adding it up hop by hop would let tiny rounding errors creep in.)
        double spinY = BallPhysics.FadeTowardsZero(
            start.AngularVelocity.Y, BallPhysics.SideSpinDecay * time);
        return BallPhysics.Classify(
            end.Position, end.Velocity, new Vec3(end.AngularVelocity.X, spinY, end.AngularVelocity.Z));
    }

    private static BallState RunTravel(
        Table table, BallState start, double time, List<CushionHit>? hits, out double travelStopTime)
    {
        if (!(table.MaxX > 0) || !(table.MaxZ > 0))
            throw new ArgumentException("The table is too small to hold a ball.", nameof(table));
        if (!table.Contains(start.Position))
            throw new ArgumentException("The ball must start on the table.", nameof(start));

        BallState state = start;
        double elapsed = 0.0;
        double remaining = time;

        for (int step = 0; step < MaxSteps; step++)
        {
            // What is the ball doing now, and for how long if nothing gets in the way?
            if (!BallPhysics.TryGetTravelPhase(state, out Vec2 acceleration, out double duration))
            {
                // Not travelling: only left-over side spin (if any) is still fading.
                travelStopTime = elapsed;
                return BallPhysics.StateAt(state, remaining);
            }

            double window = Math.Min(duration, remaining);

            if (TryFindCushionHit(table, state, acceleration, window, out double hitTime, out Cushion cushion))
            {
                // Jump to the moment of impact, then bounce.
                state = BallPhysics.StateAt(state, hitTime);
                elapsed += hitTime;
                remaining -= hitTime;
                state = Bounce(table, state, cushion, out double impactSpeed);
                hits?.Add(new CushionHit(elapsed, cushion, state.Position, impactSpeed));
                continue;
            }

            if (remaining < duration)
            {
                // The requested time arrives before anything else happens.
                travelStopTime = double.NaN; // not reached within the requested time
                return BallPhysics.StateAt(state, remaining);
            }

            // No cushion in the way: finish this stretch (e.g. sliding turns into rolling).
            state = BallPhysics.StateAt(state, duration);
            elapsed += duration;
            remaining -= duration;
        }

        throw new InvalidOperationException("The shot did not settle. This should never happen.");
    }

    // ---- Finding the next cushion ----

    /// <summary>
    /// While the ball moves with a steady acceleration, does it reach a cushion within
    /// <paramref name="window"/> seconds? If so, report when and which one (the earliest).
    /// </summary>
    internal static bool TryFindCushionHit(
        Table table, BallState state, Vec2 acceleration, double window, out double hitTime, out Cushion cushion)
    {
        hitTime = double.PositiveInfinity;
        cushion = default;

        Vec2 p = state.Position, v = state.Velocity, a = acceleration;

        // For each cushion, measure everything "outwards" (towards that cushion).
        Consider(Cushion.PlusX, p.X - table.MaxX, v.X, a.X, window, ref hitTime, ref cushion);
        Consider(Cushion.MinusX, -p.X - table.MaxX, -v.X, -a.X, window, ref hitTime, ref cushion);
        Consider(Cushion.PlusZ, p.Z - table.MaxZ, v.Z, a.Z, window, ref hitTime, ref cushion);
        Consider(Cushion.MinusZ, -p.Z - table.MaxZ, -v.Z, -a.Z, window, ref hitTime, ref cushion);

        return !double.IsPositiveInfinity(hitTime);
    }

    private static void Consider(
        Cushion candidate, double gap, double speed, double accel, double window,
        ref double bestTime, ref Cushion bestCushion)
    {
        double t = TimeToReach(gap, speed, accel, window);
        if (t < bestTime)
        {
            bestTime = t;
            bestCushion = candidate;
        }
    }

    /// <summary>
    /// The ball's distance past a cushion line follows: gap + speed x t + half x accel x t squared
    /// (gap is negative while the ball is on the table). Return the first time within the window
    /// when that reaches zero while the ball is heading outwards, or infinity if it never does.
    /// </summary>
    private static double TimeToReach(double gap, double speed, double accel, double window)
    {
        // Already touching the cushion and pushing into it: that is a hit right now.
        if (gap >= 0 && (speed > VelocityEpsilon || (speed >= -VelocityEpsilon && accel > 0)))
            return 0.0;

        double best = double.PositiveInfinity;

        void Try(double t)
        {
            if (double.IsNaN(t) || t < 0 || t > window || t >= best) return;
            if (speed + accel * t > VelocityEpsilon) best = t; // must be heading outwards at that moment
        }

        double halfAccel = 0.5 * accel;
        if (halfAccel == 0)
        {
            if (speed != 0) Try(-gap / speed);
            return best;
        }

        // Solve halfAccel x t^2 + speed x t + gap = 0 in a way that avoids rounding trouble.
        double discriminant = speed * speed - 4.0 * halfAccel * gap;
        if (discriminant < 0) return best;

        double q = -0.5 * (speed + (speed >= 0 ? 1.0 : -1.0) * Math.Sqrt(discriminant));
        Try(q / halfAccel);
        if (q != 0) Try(gap / q);
        return best;
    }

    // ---- The bounce itself ----

    /// <summary>
    /// A simple "mirror" bounce. The motion straight into the cushion is reversed and reduced
    /// by <see cref="CushionRestitution"/>, together with the matching top/back spin, so a
    /// rolling ball is still rolling when it comes off. Motion along the cushion and side
    /// spin are left untouched.
    /// </summary>
    internal static BallState Bounce(Table table, BallState state, Cushion cushion, out double impactSpeed)
    {
        Vec2 p = state.Position, v = state.Velocity;
        Vec3 w = state.AngularVelocity;

        if (cushion is Cushion.PlusX or Cushion.MinusX)
        {
            impactSpeed = Math.Abs(v.X);
            double keep = impactSpeed < CaptureSpeed ? 0.0 : -CushionRestitution;
            p = new Vec2(cushion == Cushion.PlusX ? table.MaxX : -table.MaxX, p.Z); // sit exactly on the cushion line
            v = new Vec2(keep * v.X, v.Z);
            w = new Vec3(w.X, w.Y, keep * w.Z);
        }
        else
        {
            impactSpeed = Math.Abs(v.Z);
            double keep = impactSpeed < CaptureSpeed ? 0.0 : -CushionRestitution;
            p = new Vec2(p.X, cushion == Cushion.PlusZ ? table.MaxZ : -table.MaxZ);
            v = new Vec2(v.X, keep * v.Z);
            w = new Vec3(keep * w.X, w.Y, w.Z);
        }

        return BallPhysics.Classify(p, v, w);
    }
}
