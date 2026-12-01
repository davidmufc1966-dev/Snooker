using SnookerPhysics;
using SnookerRules;

namespace SnookerViewer;

/// <summary>A shot the computer player has decided on.</summary>
public sealed record PlannedShot(
    double Speed,
    double Angle,
    double TipHeight,
    int? NominatedColour,
    string Intention);

/// <summary>
/// A very simple computer player, here only so the viewer has a frame to show.
/// It is NOT the game's opponent: it has no idea about position or safety play.
///
/// How it thinks:
///   1. For every ball it is allowed to hit and every pocket, work out the aim that
///      would send the ball to the pocket ("ghost ball" aiming), and throw away the
///      ones that are blocked or too thin a cut.
///   2. Try the most promising few on a copy of the frame, gentlest stroke first. Play
///      the first that really does pot the ball without fouling.
///   3. If no pot is on, hit a legal ball just hard enough to reach it. If even that is not
///      possible (it is snookered), try a sweep of directions for one that is not a foul.
///   4. Finally add a small random aiming error, so that it sometimes misses.
/// </summary>
public sealed class AutoPlayer
{
    private const double Diameter = 2.0 * BallPhysics.Radius;
    private const double MaxCutDegrees = 60.0;

    // The strokes tried for a pot, in order: (speed in m/s, tip height). Each speed is
    // tried with a little back spin first (which holds the cue ball) and then plain centre.
    private static readonly (double Speed, double Height)[] PotStrokes =
    {
        (0.7, -0.2), (0.7, 0.0),
        (1.0, -0.2), (1.0, 0.0),
        (1.4, -0.2), (1.4, 0.0),
        (1.9, -0.2), (1.9, 0.0),
        (2.6, -0.2), (2.6, 0.0),
    };

    private uint _seed;
    private readonly double _aimErrorDegrees;

    /// <param name="seed">Any number. The same number always gives the same frame.</param>
    /// <param name="aimErrorDegrees">How far off the aim can be, in degrees. 0 = perfect.</param>
    public AutoPlayer(uint seed, double aimErrorDegrees)
    {
        _seed = seed;
        _aimErrorDegrees = aimErrorDegrees;
    }

    public PlannedShot Choose(Frame frame)
    {
        PlannedShot plan = FindPot(frame) ?? FindSafeContact(frame) ?? FindAnyLegalDirection(frame) ?? Hopeless(frame);

        // A human-like wobble: three random numbers averaged gives mostly small errors, sometimes larger.
        double wobble = (Random() + Random() + Random()) / 3.0 * 2.0 - 1.0;
        double error = wobble * _aimErrorDegrees * Math.PI / 180.0;
        return plan with { Angle = plan.Angle + error };
    }

    // ---- Step 1 and 2: look for a pot ----

    private PlannedShot? FindPot(Frame frame)
    {
        Vec2 cue = frame.Balls[Rack.CueBall].Position;
        var candidates = new List<(double Score, int Ball, Pocket Pocket, double Angle)>();

        foreach (int ball in BallsOn(frame))
        {
            Vec2 target = frame.Balls[ball].Position;
            foreach (Pocket pocket in Table.AllPockets)
            {
                Vec2 hole = frame.Table.PocketCentre(pocket);
                double toPocket = Math.Atan2(hole.Z - target.Z, hole.X - target.X);
                var ghost = new Vec2(target.X - Diameter * Math.Cos(toPocket), target.Z - Diameter * Math.Sin(toPocket));
                if (!frame.Table.Contains(ghost)) continue;

                double aim = Math.Atan2(ghost.Z - cue.Z, ghost.X - cue.X);
                double cut = Math.Abs(NormaliseAngle(aim - toPocket)) * 180.0 / Math.PI;
                if (cut > MaxCutDegrees) continue;

                if (!PathIsClear(frame, cue, ghost, Rack.CueBall, ball)) continue;
                if (!PathIsClear(frame, target, hole, Rack.CueBall, ball)) continue;

                // Lower is better: straight, short pots first; valuable colours get a head start.
                double distance = (ghost - cue).Length + (hole - target).Length;
                double score = cut / 20.0 + distance - 0.35 * SnookerBall.Value(ball);
                candidates.Add((score, ball, pocket, aim));
            }
        }

        foreach ((_, int ball, Pocket pocket, double angle) in candidates.OrderBy(c => c.Score).Take(6))
        {
            int? nominate = SnookerBall.IsColour(ball) ? ball : null;
            // Gentlest first: a real player uses just enough pace to get the ball to the pocket.
            foreach ((double speed, double height) in PotStrokes)
            {
                Ruling ruling = frame.Clone().PlayShot(speed, angle, 0.0, height, nominate).Ruling;
                if (!ruling.IsFoul && ruling.Points > 0)
                    return new PlannedShot(speed, angle, height, nominate,
                        $"plays for the {Describe(ball)} into the {Describe(pocket)}");
            }
        }

        return null;
    }

    // ---- Step 3: no pot on ----

    private PlannedShot? FindSafeContact(Frame frame)
    {
        Vec2 cue = frame.Balls[Rack.CueBall].Position;
        foreach (int ball in BallsOn(frame).OrderBy(b => (frame.Balls[b].Position - cue).Length))
        {
            Vec2 target = frame.Balls[ball].Position;
            double angle = Math.Atan2(target.Z - cue.Z, target.X - cue.X);
            int? nominate = SnookerBall.IsColour(ball) ? ball : null;
            foreach (double speed in new[] { 0.6, 0.9, 1.3, 1.8, 2.5 }) // just hard enough to reach it
            {
                if (!frame.Clone().PlayShot(speed, angle, 0.0, 0.0, nominate).Ruling.IsFoul)
                    return new PlannedShot(speed, angle, 0.0, nominate, $"has no pot and plays safe off the {Describe(ball)}");
            }
        }
        return null;
    }

    private PlannedShot? FindAnyLegalDirection(Frame frame)
    {
        for (int degrees = 0; degrees < 360; degrees += 5)
        {
            double angle = degrees * Math.PI / 180.0;
            if (!frame.Clone().PlayShot(2.2, angle, 0.0, 0.0, null).Ruling.IsFoul)
                return new PlannedShot(2.2, angle, 0.0, null, "is in trouble and tries to escape off the cushions");
        }
        return null;
    }

    private static PlannedShot Hopeless(Frame frame)
    {
        Vec2 cue = frame.Balls[Rack.CueBall].Position;
        int ball = BallsOn(frame).First();
        Vec2 target = frame.Balls[ball].Position;
        return new PlannedShot(2.0, Math.Atan2(target.Z - cue.Z, target.X - cue.X), 0.0,
            SnookerBall.IsColour(ball) ? ball : null, "cannot find a legal shot and plays towards the ball on");
    }

    // ---- Helpers ----

    /// <summary>The balls the player is allowed to hit first, most valuable first.</summary>
    private static IEnumerable<int> BallsOn(Frame frame)
    {
        IEnumerable<int> all = Enumerable.Range(1, Rack.BallCount - 1)
            .Where(i => frame.Balls[i].Motion != MotionState.Potted);

        return frame.BallOn.Kind switch
        {
            BallOnKind.Red => all.Where(SnookerBall.IsRed),
            BallOnKind.AnyColour => all.Where(SnookerBall.IsColour).OrderByDescending(SnookerBall.Value),
            _ => all.Where(i => i == frame.BallOn.Ball),
        };
    }

    /// <summary>True if no other ball sits close enough to the straight line from a to b to get in the way.</summary>
    private static bool PathIsClear(Frame frame, Vec2 a, Vec2 b, int ignoreA, int ignoreB)
    {
        for (int i = 0; i < frame.Balls.Count; i++)
        {
            if (i == ignoreA || i == ignoreB || frame.Balls[i].Motion == MotionState.Potted) continue;
            if (DistanceToSegment(frame.Balls[i].Position, a, b) < Diameter + 0.002) return false;
        }
        return true;
    }

    private static double DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
    {
        Vec2 ab = b - a, ap = p - a;
        double lengthSquared = ab.X * ab.X + ab.Z * ab.Z;
        double t = lengthSquared > 0 ? Math.Clamp((ap.X * ab.X + ap.Z * ab.Z) / lengthSquared, 0.0, 1.0) : 0.0;
        return (p - (a + ab * t)).Length;
    }

    private static double NormaliseAngle(double angle)
    {
        while (angle > Math.PI) angle -= 2.0 * Math.PI;
        while (angle < -Math.PI) angle += 2.0 * Math.PI;
        return angle;
    }

    private static string Describe(int ball) =>
        SnookerBall.IsRed(ball) ? "red" : Rack.Name(ball).ToLowerInvariant();

    public static string Describe(Pocket pocket) => pocket switch
    {
        Pocket.BottomLeft => "bottom-left pocket",
        Pocket.BottomRight => "bottom-right pocket",
        Pocket.MiddleLeft => "left middle pocket",
        Pocket.MiddleRight => "right middle pocket",
        Pocket.TopLeft => "top-left pocket",
        _ => "top-right pocket",
    };

    // A simple, repeatable source of "random" numbers between 0 and 1.
    private double Random()
    {
        _seed = _seed * 1664525u + 1013904223u;
        return (_seed >> 8) / (double)(1u << 24);
    }
}
