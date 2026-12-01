using SnookerPhysics;
using Xunit;

namespace SnookerPhysics.Tests;

public class SimulationTests
{
    private static readonly Table Table = Table.Standard;
    private const double E = Simulation.BallRestitution;
    private const double Diameter = 2.0 * BallPhysics.Radius;

    // Overlaps smaller than this (a thousandth of a millimetre) are accepted. See the
    // notes on balls pushing each other along in Simulation.cs.
    private const double OverlapAllowance = 1e-6;

    private static BallState[] Balls(params BallState[] balls) => balls;

    // ---- Named set-ups used by the "always" tests ----

    public static IEnumerable<object[]> SetUps() => new[]
    {
        new object[] { "head-on" },
        new object[] { "cut" },
        new object[] { "screw" },
        new object[] { "follow" },
        new object[] { "line of touching balls" },
        new object[] { "ball against cushion" },
        new object[] { "two moving balls" },
        new object[] { "break-off" },
        new object[] { "hard break-off with side" },
        new object[] { "pot the black" },
        new object[] { "pot then in-off" },
    };

    private static BallState[] SetUp(string name) => name switch
    {
        "head-on" => Balls(
            BallPhysics.Strike(2.0),
            BallState.AtRest(new Vec2(0.3, 0.0))),
        "cut" => Balls(
            BallPhysics.Strike(3.0),
            BallState.AtRest(new Vec2(0.5, 0.03))),
        "screw" => Balls(
            BallPhysics.Strike(3.0, 0.0, -0.6),
            BallState.AtRest(new Vec2(0.3, 0.0))),
        "follow" => Balls(
            BallPhysics.Strike(3.0, 0.0, 0.6),
            BallState.AtRest(new Vec2(0.3, 0.0))),
        "line of touching balls" => Balls(
            BallPhysics.Strike(2.0, 0.0, 0.4),
            BallState.AtRest(new Vec2(0.5, 0.0)),
            BallState.AtRest(new Vec2(0.5 + Diameter, 0.0)),
            BallState.AtRest(new Vec2(0.5 + 2 * Diameter, 0.0))),
        "ball against cushion" => Balls(
            BallPhysics.Strike(4.0, 0.0, 0.5, 0.0, new Vec2(1.0, 0.0)),
            BallState.AtRest(new Vec2(Table.Standard.MaxX, 0.0))),
        "two moving balls" => Balls(
            BallPhysics.Strike(3.0, 0.2, 0.1, 0.3, new Vec2(-1.0, -0.3)),
            BallPhysics.Strike(2.5, -0.3, -0.2, 2.8, new Vec2(1.0, -0.2)),
            BallState.AtRest(new Vec2(0.0, 0.1))),
        "break-off" => BreakOff(5.0, 0.0),
        "hard break-off with side" => BreakOff(9.0, 0.5),
        "pot the black" => PocketTests.PotTheBlack(2.0, -0.3),
        "pot then in-off" => PocketTests.PotTheBlack(3.0, 0.6),
        _ => throw new ArgumentException(name),
    };

    // The cue ball is played from the D into the right-hand end of the back row of reds.
    private static BallState[] BreakOff(double speed, double side)
    {
        BallState[] balls = Rack.Standard(Table);
        Vec2 from = balls[Rack.CueBall].Position;
        Vec2 target = balls[Rack.BallCount - 1].Position;
        double angle = Math.Atan2(target.Z - from.Z, target.X - from.X);
        balls[Rack.CueBall] = BallPhysics.Strike(speed, side, 0.0, angle, from);
        return balls;
    }

    private static double TotalEnergy(BallState[] balls) => balls.Sum(BallPhysics.KineticEnergy);

    // ---- Always: stops, energy never rises, balls stay on the table and never pass through each other ----
    [Theory]
    [MemberData(nameof(SetUps))]
    public void EveryShot_Settles_LosesEnergy_AndKeepsBallsApartAndOnTheTable(string name)
    {
        BallState[] start = SetUp(name);
        double restTime = Simulation.TimeToRest(Table, start);
        Assert.True(double.IsFinite(restTime));

        foreach (BallState ball in Simulation.StateAt(Table, start, restTime + 1e-6))
            Assert.True(ball.Motion is MotionState.Stationary or MotionState.Potted, $"Ball still {ball.Motion}");

        // (Fewer samples for the slowest set-ups, purely to keep the tests quick.)
        int samples = start.Length > 10 || name == "line of touching balls" ? 300 : 1500;
        double previous = TotalEnergy(start);
        double slack = previous * 1e-12;
        for (int s = 1; s <= samples; s++)
        {
            double t = (restTime + 0.5) * s / samples;
            BallState[] balls = Simulation.StateAt(Table, start, t);

            double energy = TotalEnergy(balls);
            Assert.True(energy <= previous + slack, $"Energy rose at t={t}: {previous} -> {energy}");
            previous = energy;

            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i].Motion == MotionState.Potted) continue; // potted balls are out of play
                Assert.True(Table.Contains(balls[i].Position), $"Ball {i} left the table at t={t}");
                for (int j = i + 1; j < balls.Length; j++)
                {
                    if (balls[j].Motion == MotionState.Potted) continue;
                    double distance = (balls[j].Position - balls[i].Position).Length;
                    Assert.True(distance >= Diameter - OverlapAllowance,
                        $"Balls {i} and {j} overlap by {Diameter - distance} m at t={t}");
                }
            }
        }
    }

    // ---- Same input, identical output ----
    [Theory]
    [MemberData(nameof(SetUps))]
    public void SameInputAlwaysGivesIdenticalOutput(string name)
    {
        BallState[] a = SetUp(name);
        BallState[] b = SetUp(name);

        Assert.Equal(Simulation.Events(Table, a), Simulation.Events(Table, b));
        foreach (double t in new[] { 0.0, 0.2, 1.0, 3.0, 12.0 })
            Assert.Equal(Simulation.StateAt(Table, a, t), Simulation.StateAt(Table, b, t));
    }

    // ---- A straight hit passes on almost all the speed ----
    [Fact]
    public void HeadOnHit_HappensWhenTheFormulaSays_AndSharesSpeedCorrectly()
    {
        const double v0 = 2.0;
        BallState[] start = SetUp("head-on");

        // By hand: the cue ball slides 0.3 m minus one ball width before touching.
        double decel = BallPhysics.SlidingFriction * BallPhysics.Gravity;
        double distance = 0.3 - Diameter;
        double arrivalSpeed = Math.Sqrt(v0 * v0 - 2.0 * decel * distance);
        double arrivalTime = (v0 - arrivalSpeed) / decel;

        ShotEvent hit = Simulation.Events(Table, start)[0];
        Assert.Equal(ShotEventKind.BallHitsBall, hit.Kind);
        Assert.Equal(0, hit.Ball);
        Assert.Equal(1, hit.OtherBall);
        Assert.Equal(arrivalTime, hit.Time, 9);
        Assert.Equal(arrivalSpeed, hit.ImpactSpeed, 9);

        BallState[] after = Simulation.StateAt(Table, start, hit.Time + 1e-9);
        Assert.Equal((1 - E) / 2 * arrivalSpeed, after[0].Velocity.X, 6); // cue ball keeps 2.5%
        Assert.Equal((1 + E) / 2 * arrivalSpeed, after[1].Velocity.X, 6); // object ball takes 97.5%
        Assert.Equal(0.0, after[1].Velocity.Z, 9);
        Assert.Equal(MotionState.Sliding, after[1].Motion); // it starts with no spin, so it skids first
    }

    // ---- An angled hit: momentum is conserved and the object ball leaves along the line of centres ----
    [Fact]
    public void CutShot_ConservesMomentum_AndSendsObjectBallAlongLineOfCentres()
    {
        BallState[] start = SetUp("cut");
        ShotEvent hit = Simulation.Events(Table, start)[0];

        BallState[] before = Simulation.StateAt(Table, start, hit.Time - 1e-9);
        BallState[] after = Simulation.StateAt(Table, start, hit.Time + 1e-9);

        Vec2 momentumBefore = before[0].Velocity + before[1].Velocity;
        Vec2 momentumAfter = after[0].Velocity + after[1].Velocity;
        Assert.Equal(momentumBefore.X, momentumAfter.X, 6);
        Assert.Equal(momentumBefore.Z, momentumAfter.Z, 6);

        // Object ball direction matches the line joining the two centres at impact.
        Vec2 line = before[1].Position - before[0].Position;
        Vec2 objectVelocity = after[1].Velocity;
        double sideways = (line.X * objectVelocity.Z - line.Z * objectVelocity.X) / line.Length;
        Assert.Equal(0.0, sideways, 6);
        Assert.True(objectVelocity.Length > 0.5);

        // The cue ball's speed ACROSS that line is unchanged.
        double Across(Vec2 v) => (line.X * v.Z - line.Z * v.X) / line.Length;
        Assert.Equal(Across(before[0].Velocity), Across(after[0].Velocity), 6);

        // Spin is untouched by the collision.
        Assert.Equal(before[0].AngularVelocity.Z, after[0].AngularVelocity.Z, 4);
    }

    // ---- Back spin brings the cue ball back; top spin sends it on ----
    [Fact]
    public void ScrewShot_BringsTheCueBallBack()
    {
        BallState[] start = SetUp("screw");
        double hitTime = Simulation.Events(Table, start)[0].Time;
        double impactX = Simulation.StateAt(Table, start, hitTime)[0].Position.X;

        // Just after the hit the object ball is heading away up the table...
        BallState[] soonAfter = Simulation.StateAt(Table, start, hitTime + 0.2);
        Assert.True(soonAfter[1].Velocity.X > 1.0, "Object ball should have gone forward.");

        // ...and a little later the cue ball is rolling back towards the player.
        BallState[] later = Simulation.StateAt(Table, start, hitTime + 0.45);
        Assert.True(later[0].Velocity.X < -0.2, "Cue ball should be coming back.");
        Assert.True(later[0].Position.X < impactX - 0.02, "Cue ball should be behind where it hit.");
    }

    [Fact]
    public void FollowShot_SendsTheCueBallOnAfterTheObjectBall()
    {
        BallState[] start = SetUp("follow");
        IReadOnlyList<ShotEvent> events = Simulation.Events(Table, start);
        double hitTime = events[0].Time;
        double impactX = Simulation.StateAt(Table, start, hitTime)[0].Position.X;

        // Shortly after the hit the cue ball has run on past the impact point.
        BallState cue = Simulation.StateAt(Table, start, hitTime + 0.4)[0];
        Assert.True(cue.Position.X > impactX + 0.1);
        Assert.True(cue.Velocity.X > 0);
    }

    // ---- A row of touching balls passes the hit down the line ----
    [Fact]
    public void LineOfTouchingBalls_PassesTheHitToTheLastBall()
    {
        BallState[] start = SetUp("line of touching balls");
        IReadOnlyList<ShotEvent> events = Simulation.Events(Table, start);
        double hitTime = events[0].Time;

        BallState[] before = Simulation.StateAt(Table, start, hitTime - 1e-9);
        BallState[] after = Simulation.StateAt(Table, start, hitTime + 1e-6);

        // The last ball in the row gets most of the speed.
        Assert.True(after[3].Velocity.X > 0.85 * before[0].Velocity.X);
        Assert.True(after[3].Velocity.X > after[2].Velocity.X);
        Assert.True(after[1].Velocity.X < 0.1 && after[2].Velocity.X < 0.1); // the middle balls barely move

        // Total momentum is the same before and after.
        Assert.Equal(before.Sum(b => b.Velocity.X), after.Sum(b => b.Velocity.X), 4);
    }

    // ---- A recorded shot (how the game animates) agrees with working it out directly ----
    [Theory]
    [MemberData(nameof(SetUps))]
    public void RecordedShot_AgreesWithTheDirectAnswer_AtEveryMoment(string name)
    {
        BallState[] start = SetUp(name);
        ShotPlayback playback = Simulation.Record(Table, start);

        Assert.Equal(Simulation.Events(Table, start), playback.Events);
        Assert.Equal(Simulation.TimeToRest(Table, start), playback.Duration, 9);
        Assert.True(playback.TravelDuration <= playback.Duration);

        // Sample the whole shot, including a little past the end.
        const int samples = 400;
        for (int s = 0; s <= samples; s++)
        {
            double t = (playback.Duration + 0.5) * s / samples;
            BallState[] direct = Simulation.StateAt(Table, start, t);
            BallState[] recorded = playback.StateAt(t);
            for (int i = 0; i < direct.Length; i++)
            {
                Assert.Equal(direct[i].Motion == MotionState.Potted, recorded[i].Motion == MotionState.Potted);
                Assert.InRange((recorded[i].Position - direct[i].Position).Length, 0.0, 1e-9);
            }
        }

        // Nothing is travelling once the travel time is up, and the final positions match.
        BallState[] atTravelEnd = playback.StateAt(playback.TravelDuration + 1e-6);
        Assert.DoesNotContain(atTravelEnd, b => b.Motion is MotionState.Sliding or MotionState.Rolling);
        for (int i = 0; i < atTravelEnd.Length; i++)
            Assert.InRange((atTravelEnd[i].Position - playback.FinalBalls[i].Position).Length, 0.0, 1e-9);

        foreach (BallState ball in playback.FinalBalls)
            Assert.True(ball.Motion is MotionState.Stationary or MotionState.Potted);
    }

    // ---- A warning, kept as a test: do not animate a pack of balls in small steps ----
    [Fact]
    public void SteppingABreakOffInSmallSteps_CanScatterThePackDifferently()
    {
        // Restarting the calculation every sixtieth of a second introduces rounding
        // differences in the sixteenth decimal place. A pack of touching balls magnifies
        // those into a visibly different result. The recorded shot above avoids this.
        BallState[] start = SetUp("break-off");
        BallState[] expected = Simulation.StateAt(Table, start, Simulation.TimeToRest(Table, start) + 1.0);

        BallState[] balls = start;
        for (int step = 0; step < 20_000 && balls.Any(b => b.Motion is MotionState.Sliding or MotionState.Rolling); step++)
            balls = Simulation.StateAt(Table, balls, 1.0 / 60.0);

        // Still a perfectly valid shot: everything stops, nothing is lost.
        Assert.DoesNotContain(balls, b => b.Motion is MotionState.Sliding or MotionState.Rolling);
        Assert.Equal(expected.Length, balls.Length);
    }

    // ---- One ball on its own behaves exactly as in step 2 ----
    [Fact]
    public void SingleBall_MatchesTheOneBallCushionCode()
    {
        // (The one-ball code knows nothing about pockets, so compare on a table without them.)
        Table noPockets = Table.WithoutPockets();
        BallState start = BallPhysics.Strike(6.0, 0.3, -0.2, 0.7);
        foreach (double t in new[] { 0.0, 0.3, 1.0, 2.5, 6.0, 40.0 })
        {
            BallState expected = TablePhysics.StateAt(noPockets, start, t);
            BallState actual = Simulation.StateAt(noPockets, Balls(start), t)[0];
            Assert.Equal(expected.Motion, actual.Motion);
            Assert.Equal(expected.Position.X, actual.Position.X, 9);
            Assert.Equal(expected.Position.Z, actual.Position.Z, 9);
            Assert.Equal(expected.Velocity.X, actual.Velocity.X, 9);
            Assert.Equal(expected.Velocity.Z, actual.Velocity.Z, 9);
        }
        Assert.Equal(TablePhysics.CushionHits(noPockets, start).Count, Simulation.Events(noPockets, Balls(start)).Count);
    }

    // ---- The standard layout ----
    [Fact]
    public void StandardRack_Has22Balls_NoneOverlapping_AllOnTheTable()
    {
        BallState[] balls = Rack.Standard(Table);
        Assert.Equal(22, balls.Length);

        for (int i = 0; i < balls.Length; i++)
        {
            Assert.True(Table.Contains(balls[i].Position));
            for (int j = i + 1; j < balls.Length; j++)
                Assert.True((balls[j].Position - balls[i].Position).Length >= Diameter - 1e-12);
        }

        // Nothing moves if nobody plays a shot.
        Assert.Empty(Simulation.Events(Table, balls));
        Assert.Equal(0.0, Simulation.TimeToRest(Table, balls));
    }

    [Fact]
    public void BreakOff_ScattersTheReds()
    {
        BallState[] start = SetUp("break-off");
        IReadOnlyList<ShotEvent> events = Simulation.Events(Table, start);
        Assert.Contains(events, e => e.Kind == ShotEventKind.BallHitsBall);
        Assert.True(events.Count < 100_000);

        BallState[] end = Simulation.StateAt(Table, start, Simulation.TimeToRest(Table, start) + 1e-6);
        int redsMoved = 0;
        for (int i = Rack.FirstRed; i < Rack.BallCount; i++)
            if ((end[i].Position - start[i].Position).Length > 0.001) redsMoved++;
        Assert.True(redsMoved >= 5, $"Only {redsMoved} reds moved.");
    }

    [Fact]
    public void OverlappingBallsAtTheStart_AreRejected()
    {
        BallState[] start = Balls(BallState.AtRest(new Vec2(0, 0)), BallState.AtRest(new Vec2(0.01, 0)));
        Assert.Throws<ArgumentException>(() => Simulation.StateAt(Table, start, 1.0));
    }
}
