namespace SnookerPhysics;

/// <summary>
/// Any number of balls on a table with cushions and pockets, colliding with each other.
///
/// The idea: between "events" every ball moves by the exact formulas in
/// <see cref="BallPhysics"/>. An event is a ball hitting a ball, a ball hitting a cushion,
/// a ball dropping into a pocket, or a ball changing from sliding to rolling (or stopping). We calculate when the next
/// event happens, jump every ball straight to that moment, deal with it, and repeat.
/// There is no stepping forward in small time slices.
/// </summary>
public static class Simulation
{
    /// <summary>
    /// How bouncy the balls are against each other. 0.95 means two balls separate at 95%
    /// of the speed they came together. A placeholder to tune later.
    /// </summary>
    public const double BallRestitution = 0.95;

    // Balls meeting slower than this (1 mm per second) just settle against each other
    // instead of bouncing. This prevents endless microscopic collisions between balls
    // that are resting against, or being pushed along by, one another.
    private const double GentleContactSpeed = 1e-3;

    // When one ball is pushing another along (for example a cue ball with top spin
    // following through a ball that is blocked), the pair is handled as a rapid series of
    // tiny taps. A tap is triggered once the balls are pressing together at this speed,
    // and taps slower than twice the gentle speed lose no energy, which stops the balls
    // gradually sinking into each other.
    private const double PushTapSpeed = 1.5 * GentleContactSpeed;
    private const double LosslessTapLimit = 2.0 * GentleContactSpeed;

    // Two balls count as "touching" when the square of their centre distance is within
    // this much of the touching value. It corresponds to a gap of about a millionth of a millimetre.
    private const double ContactTolerance = 1e-10;

    // Closing speeds below this (a billionth of a metre per second) count as "not closing".
    private const double ClosingSpeedEpsilon = 1e-9;

    private const double BallDiameter = 2.0 * BallPhysics.Radius;

    // A safety net: no real shot gets anywhere near this many events.
    private const int MaxSteps = 5_000_000;

    /// <summary>
    /// Given every ball's state at one moment, return every ball's state
    /// <paramref name="time"/> seconds later. The result is in the same order as the input.
    /// </summary>
    public static BallState[] StateAt(Table table, IReadOnlyList<BallState> start, double time)
    {
        if (double.IsNaN(time) || time < 0)
            throw new ArgumentOutOfRangeException(nameof(time), "Time must be zero or more.");
        return Run(table, start, time, null, out _);
    }

    /// <summary>
    /// Everything that happens in the shot, in order, until all balls have stopped.
    /// The first contact between any two balls is always listed. After that, the tiny
    /// repeated taps between balls that are resting against or pushing each other
    /// (slower than 2 mm per second) are left out, so the list stays readable.
    /// </summary>
    public static IReadOnlyList<ShotEvent> Events(Table table, IReadOnlyList<BallState> start)
    {
        var all = new List<ShotEvent>();
        Run(table, start, double.PositiveInfinity, all, out _);

        var events = new List<ShotEvent>();
        var alreadyMet = new HashSet<(int, int)>();
        foreach (ShotEvent e in all)
        {
            if (e.Kind == ShotEventKind.BallHitsBall)
            {
                bool firstMeeting = alreadyMet.Add((e.Ball, e.OtherBall!.Value));
                if (!firstMeeting && e.ImpactSpeed < LosslessTapLimit) continue;
            }
            events.Add(e);
        }
        return events;
    }

    /// <summary>How long (seconds) until every ball is completely at rest, spin included.</summary>
    public static double TimeToRest(Table table, IReadOnlyList<BallState> start)
    {
        BallState[] end = Run(table, start, double.PositiveInfinity, null, out double travelStopTime);
        double longest = travelStopTime;
        for (int i = 0; i < end.Length; i++)
        {
            if (end[i].Motion == MotionState.Potted) continue; // a potted ball's spin no longer matters
            longest = Math.Max(longest, Math.Abs(start[i].AngularVelocity.Y) / BallPhysics.SideSpinDecay);
        }
        return longest;
    }

    // ---- The engine ----

    private enum NextKind { TimeIsUp, PhaseEnds, Cushion, Collision, Pocket }

    private static BallState[] Run(
        Table table, IReadOnlyList<BallState> start, double time, List<ShotEvent>? events, out double travelStopTime)
    {
        Validate(table, start);

        int count = start.Count;
        var balls = new BallState[count];
        for (int i = 0; i < count; i++) balls[i] = start[i];

        var travelling = new bool[count];
        var acceleration = new Vec2[count];
        var duration = new double[count];

        double elapsed = 0.0;
        double remaining = time;
        travelStopTime = double.NaN;

        for (int step = 0; step < MaxSteps; step++)
        {
            // What is each ball doing right now?
            bool anyTravelling = false;
            for (int i = 0; i < count; i++)
            {
                travelling[i] = BallPhysics.TryGetTravelPhase(balls[i], out acceleration[i], out duration[i]);
                anyTravelling |= travelling[i];
            }

            if (!anyTravelling)
            {
                travelStopTime = elapsed;
                break;
            }

            // Find the earliest thing that happens next.
            NextKind kind = NextKind.TimeIsUp;
            double nextTime = remaining;
            int ballA = -1, ballB = -1;
            Cushion cushion = default;
            Pocket pocket = default;

            for (int i = 0; i < count; i++)
            {
                if (travelling[i] && duration[i] < nextTime)
                {
                    nextTime = duration[i];
                    kind = NextKind.PhaseEnds;
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (!travelling[i]) continue;
                if (TablePhysics.TryFindCushionHit(table, balls[i], acceleration[i], nextTime, out double t, out Cushion c))
                {
                    nextTime = t;
                    kind = NextKind.Cushion;
                    ballA = i;
                    cushion = c;
                }
            }

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (!travelling[i] && !travelling[j]) continue;
                    if (balls[i].Motion == MotionState.Potted || balls[j].Motion == MotionState.Potted) continue;
                    double t = CollisionTime(balls[i], acceleration[i], balls[j], acceleration[j], nextTime);
                    if (t <= nextTime)
                    {
                        nextTime = t;
                        kind = NextKind.Collision;
                        ballA = i;
                        ballB = j;
                    }
                }
            }

            // Pockets are checked last so that, if a ball reaches a pocket at the very same
            // instant as something else, the pocket wins.
            for (int i = 0; i < count; i++)
            {
                if (!travelling[i]) continue;
                foreach (Pocket candidate in Table.AllPockets)
                {
                    double t = PocketTime(table, candidate, balls[i], acceleration[i], nextTime);
                    if (t <= nextTime)
                    {
                        nextTime = t;
                        kind = NextKind.Pocket;
                        ballA = i;
                        pocket = candidate;
                    }
                }
            }

            // Jump every ball to that moment.
            if (nextTime > 0)
            {
                for (int i = 0; i < count; i++)
                    balls[i] = BallPhysics.StateAt(balls[i], nextTime);
                elapsed += nextTime;
                remaining -= nextTime;
            }

            // Deal with it.
            switch (kind)
            {
                case NextKind.TimeIsUp:
                    return WithExactSideSpin(balls, start, time);

                case NextKind.Cushion:
                    balls[ballA] = TablePhysics.Bounce(table, balls[ballA], cushion, out double cushionSpeed);
                    events?.Add(new ShotEvent(elapsed, ShotEventKind.BallHitsCushion, ballA, null, cushion, cushionSpeed));
                    break;

                case NextKind.Collision:
                    Collide(table, ref balls[ballA], ref balls[ballB], out double ballSpeed);
                    events?.Add(new ShotEvent(elapsed, ShotEventKind.BallHitsBall, ballA, ballB, null, ballSpeed));
                    break;

                case NextKind.Pocket:
                    double entrySpeed = balls[ballA].Speed;
                    balls[ballA] = new BallState(table.PocketCentre(pocket), Vec2.Zero, Vec3.Zero, MotionState.Potted);
                    events?.Add(new ShotEvent(elapsed, ShotEventKind.BallPotted, ballA, null, null, entrySpeed, pocket));
                    break;

                case NextKind.PhaseEnds:
                    break; // Jumping to that moment already switched the ball to its next phase.
            }
        }

        if (double.IsNaN(travelStopTime))
            throw new InvalidOperationException("The shot did not settle. This should never happen.");

        return WithExactSideSpin(balls, start, time);
    }

    // Side spin is never changed by a collision or a bounce, so work it out in one go from
    // the start of the shot. (Adding it up hop by hop would let tiny rounding errors creep in.)
    private static BallState[] WithExactSideSpin(BallState[] balls, IReadOnlyList<BallState> start, double time)
    {
        for (int i = 0; i < balls.Length; i++)
        {
            if (balls[i].Motion == MotionState.Potted) continue;
            double spinY = BallPhysics.FadeTowardsZero(
                start[i].AngularVelocity.Y, BallPhysics.SideSpinDecay * time);
            Vec3 w = balls[i].AngularVelocity;
            balls[i] = BallPhysics.Classify(balls[i].Position, balls[i].Velocity, new Vec3(w.X, spinY, w.Z));
        }
        return balls;
    }

    private static void Validate(Table table, IReadOnlyList<BallState> start)
    {
        if (!(table.MaxX > 0) || !(table.MaxZ > 0))
            throw new ArgumentException("The table is too small to hold a ball.", nameof(table));

        for (int i = 0; i < start.Count; i++)
        {
            if (start[i].Motion == MotionState.Potted) continue; // out of play: anything goes

            if (!table.Contains(start[i].Position))
                throw new ArgumentException($"Ball {i} must start on the table.", nameof(start));

            for (int j = i + 1; j < start.Count; j++)
            {
                if (start[j].Motion == MotionState.Potted) continue;
                if ((start[j].Position - start[i].Position).Length < BallDiameter - 1e-6)
                    throw new ArgumentException($"Balls {i} and {j} start overlapping.", nameof(start));
            }
        }
    }

    // ---- When do two balls touch? ----

    /// <summary>
    /// The first moment within <paramref name="window"/> seconds at which the two balls
    /// collide, or infinity if they do not. Each ball moves with a steady acceleration.
    /// </summary>
    private static double CollisionTime(
        BallState first, Vec2 firstAccel, BallState second, Vec2 secondAccel, double window)
    {
        Vec2 p = second.Position - first.Position;          // where the second ball is, seen from the first
        Vec2 v = second.Velocity - first.Velocity;          // how that is changing
        Vec2 a = (secondAccel - firstAccel) * 0.5;          // and how that change is changing

        double gapSquared = Dot(p, p) - BallDiameter * BallDiameter;

        // Quick way out: too far apart to possibly meet in the time available.
        if (gapSquared > 0)
        {
            double maxClosing = (first.Velocity.Length + second.Velocity.Length) * window
                              + 0.5 * (firstAccel.Length + secondAccel.Length) * window * window;
            if (Math.Sqrt(Dot(p, p)) - BallDiameter > maxClosing) return double.PositiveInfinity;
        }

        // (distance between centres) squared, minus (one ball diameter) squared, as a polynomial in time.
        // It is zero exactly when the balls touch.
        double[] gap =
        {
            gapSquared,
            2.0 * Dot(p, v),
            Dot(v, v) + 2.0 * Dot(a, p),
            2.0 * Dot(a, v),
            Dot(a, a),
        };

        double best = double.PositiveInfinity;

        if (gapSquared <= ContactTolerance)
        {
            // Already touching. If they are closing on each other right now, deal with it
            // straight away. Otherwise (for example one ball being pushed along by another)
            // wait until they are pressing together at a meaningful speed.
            double[] closing =
            {
                gap[1] + 2.0 * BallDiameter * PushTapSpeed,
                2.0 * gap[2],
                3.0 * gap[3],
                4.0 * gap[4],
            };

            bool closingNow = gap[1] < -2.0 * BallDiameter * ClosingSpeedEpsilon;
            double t = closingNow ? 0.0 : Polynomial.FirstDownwardCrossing(closing, window, 0.0);
            if (t <= window && Polynomial.Evaluate(gap, t) <= ContactTolerance) best = t;
        }

        // The normal case: the balls are apart and come together.
        double crossing = Polynomial.FirstDownwardCrossing(gap, window, ContactTolerance);
        return Math.Min(best, crossing);
    }

    // ---- When does a ball reach a pocket? ----

    /// <summary>
    /// The first moment within <paramref name="window"/> seconds at which the ball's centre
    /// enters the pocket's catch zone, or infinity if it does not.
    /// </summary>
    private static double PocketTime(Table table, Pocket pocket, BallState ball, Vec2 accel, double window)
    {
        double radius = table.PocketRadius(pocket);
        if (!(radius > 0.0)) return double.PositiveInfinity; // no pocket here

        Vec2 p = ball.Position - table.PocketCentre(pocket); // where the ball is, seen from the pocket
        Vec2 v = ball.Velocity;
        Vec2 a = accel * 0.5;

        double outsideBy = Dot(p, p) - radius * radius;
        if (outsideBy <= 0.0) return 0.0; // already in the catch zone

        // Quick way out: too far away to get there in the time available.
        double maxTravel = v.Length * window + accel.Length * 0.5 * window * window;
        if (Math.Sqrt(Dot(p, p)) - radius > maxTravel) return double.PositiveInfinity;

        // (distance from pocket centre) squared, minus (pocket radius) squared, as a polynomial in time.
        double[] distance =
        {
            outsideBy,
            2.0 * Dot(p, v),
            Dot(v, v) + 2.0 * Dot(a, p),
            2.0 * Dot(a, v),
            Dot(a, a),
        };

        return Polynomial.FirstDownwardCrossing(distance, window, 0.0);
    }

    // ---- The collision itself ----

    /// <summary>
    /// A smooth, equal-weight collision. Along the line joining the two centres the balls
    /// swap speed (keeping <see cref="BallRestitution"/> of the closing speed). Speed across
    /// that line, and all spin, are left untouched.
    /// </summary>
    private static void Collide(Table table, ref BallState first, ref BallState second, out double impactSpeed)
    {
        Vec2 line = second.Position - first.Position;
        double distance = line.Length;
        var n = new Vec2(line.X / distance, line.Z / distance);

        // If the balls have sunk into each other by a hair (this can happen while one is
        // pushing the other along), nudge them apart so they are exactly touching.
        double overlap = BallDiameter - distance;
        if (overlap > 0.0)
        {
            first = first with { Position = KeepOnTable(table, first.Position - n * (0.5 * overlap)) };
            second = second with { Position = KeepOnTable(table, second.Position + n * (0.5 * overlap)) };
        }

        double firstAlong = Dot(first.Velocity, n);
        double secondAlong = Dot(second.Velocity, n);
        impactSpeed = firstAlong - secondAlong;
        if (impactSpeed <= 0.0) return; // already moving apart: nothing to do

        double restitution =
            impactSpeed < GentleContactSpeed ? 0.0 :
            impactSpeed < LosslessTapLimit ? 1.0 :
            BallRestitution;
        double average = 0.5 * (firstAlong + secondAlong);
        double half = 0.5 * restitution * impactSpeed;

        Vec2 firstVelocity = first.Velocity + n * (average - half - firstAlong);
        Vec2 secondVelocity = second.Velocity + n * (average + half - secondAlong);

        first = BallPhysics.Classify(first.Position, firstVelocity, first.AngularVelocity);
        second = BallPhysics.Classify(second.Position, secondVelocity, second.AngularVelocity);
    }

    private static Vec2 KeepOnTable(Table table, Vec2 p) =>
        new(Math.Clamp(p.X, -table.MaxX, table.MaxX), Math.Clamp(p.Z, -table.MaxZ, table.MaxZ));

    private static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;
}
