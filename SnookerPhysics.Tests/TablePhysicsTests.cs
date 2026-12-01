using SnookerPhysics;
using Xunit;

namespace SnookerPhysics.Tests;

public class TablePhysicsTests
{
    private static readonly Table Table = Table.Standard;
    private const double E = TablePhysics.CushionRestitution;

    // A spread of shots: (start X, start Z, speed, side offset, height offset, aim angle)
    public static IEnumerable<object[]> AssortedShots() => new[]
    {
        new object[] { 0.0, 0.0, 2.0, 0.0, 0.0, 0.0 },      // straight up the table
        new object[] { 0.0, 0.0, 6.0, 0.0, 0.0, 0.3 },      // hard, several cushions
        new object[] { -1.0, 0.5, 8.0, 0.0, 0.4, 0.7854 },  // very hard diagonal, many cushions
        new object[] { 1.2, -0.6, 4.0, 0.5, 0.0, 2.2 },     // with side spin
        new object[] { 0.5, 0.2, 5.0, 0.0, 0.8, 1.5708 },   // heavy top spin straight at a side cushion
        new object[] { 0.5, 0.2, 5.0, 0.0, -0.8, -1.5708 }, // heavy back spin straight at a side cushion
        new object[] { 1.7, 0.0, 3.0, 0.0, -0.5, 0.0 },     // screw shot starting right by a cushion
        new object[] { -1.5, -0.8, 7.0, -0.4, 0.3, 3.9 },   // into a corner area
        new object[] { 0.0, 0.0, 0.3, 0.0, 0.0, 1.0 },      // too gentle to reach a cushion
        new object[] { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 },      // not hit at all
    };

    private static BallState Shot(double x, double z, double speed, double side, double height, double angle) =>
        BallPhysics.Strike(speed, side, height, angle, new Vec2(x, z));

    // ---- The ball never leaves the table ----
    [Theory]
    [MemberData(nameof(AssortedShots))]
    public void BallAlwaysStaysOnTheTable(double x, double z, double speed, double side, double height, double angle)
    {
        BallState start = Shot(x, z, speed, side, height, angle);
        double restTime = TablePhysics.TimeToRest(Table, start);

        const int samples = 4000;
        for (int i = 0; i <= samples; i++)
        {
            double t = (restTime + 0.5) * i / samples;
            BallState ball = TablePhysics.StateAt(Table, start, t);
            Assert.True(Table.Contains(ball.Position), $"Ball left the table at t={t}: {ball.Position}");
        }

        foreach (CushionHit hit in TablePhysics.CushionHits(Table, start))
            Assert.True(Table.Contains(hit.Position));
    }

    // ---- Always stops, and energy never increases (now with bounces) ----
    [Theory]
    [MemberData(nameof(AssortedShots))]
    public void BallAlwaysEndsStationary_AndEnergyNeverIncreases(double x, double z, double speed, double side, double height, double angle)
    {
        BallState start = Shot(x, z, speed, side, height, angle);
        double restTime = TablePhysics.TimeToRest(Table, start);
        Assert.True(double.IsFinite(restTime));

        // (A billionth of a second is allowed for rounding built up over many bounces.)
        foreach (double t in new[] { restTime + 1e-9, restTime + 1.0, restTime * 10 + 100.0 })
        {
            BallState end = TablePhysics.StateAt(Table, start, t);
            Assert.Equal(MotionState.Stationary, end.Motion);
            Assert.Equal(0.0, BallPhysics.KineticEnergy(end));
        }

        const int samples = 5000;
        double previous = BallPhysics.KineticEnergy(start);
        double slack = previous * 1e-12;
        for (int i = 1; i <= samples; i++)
        {
            double t = (restTime + 0.5) * i / samples;
            double energy = BallPhysics.KineticEnergy(TablePhysics.StateAt(Table, start, t));
            Assert.True(energy <= previous + slack, $"Energy rose at t={t}: {previous} -> {energy}");
            previous = energy;
        }
    }

    // ---- Same input, identical output ----
    [Theory]
    [MemberData(nameof(AssortedShots))]
    public void SameInputAlwaysGivesIdenticalOutput(double x, double z, double speed, double side, double height, double angle)
    {
        BallState a = Shot(x, z, speed, side, height, angle);
        BallState b = Shot(x, z, speed, side, height, angle);

        foreach (double t in new[] { 0.0, 0.1, 0.5, 1.0, 2.5, 7.0, 30.0 })
            Assert.Equal(TablePhysics.StateAt(Table, a, t), TablePhysics.StateAt(Table, b, t));

        Assert.Equal(TablePhysics.CushionHits(Table, a), TablePhysics.CushionHits(Table, b));
        Assert.Equal(TablePhysics.TimeToRest(Table, a), TablePhysics.TimeToRest(Table, b));
    }

    // ---- Asking in one go or in two stages gives the same answer ----
    [Theory]
    [MemberData(nameof(AssortedShots))]
    public void AskingInTwoStages_MatchesAskingInOne(double x, double z, double speed, double side, double height, double angle)
    {
        BallState start = Shot(x, z, speed, side, height, angle);
        foreach ((double first, double second) in new[] { (0.2, 0.3), (0.7, 1.9), (1.3, 6.0), (4.0, 20.0) })
        {
            BallState oneGo = TablePhysics.StateAt(Table, start, first + second);
            BallState twoStages = TablePhysics.StateAt(Table, TablePhysics.StateAt(Table, start, first), second);
            AssertClose(oneGo, twoStages, 1e-9);
        }
    }

    // ---- A straight, rolling ball comes straight back at 80% speed ----
    [Fact]
    public void RollingBall_HitsCushionHeadOn_ComesStraightBackSlower()
    {
        const double v0 = 2.0;
        BallState start = BallPhysics.Strike(v0, 0.0, 0.4); // 0.4 above centre = rolling from the start
        Assert.Equal(MotionState.Rolling, start.Motion);

        // Work out by hand when it should arrive and how fast.
        double decel = BallPhysics.RollingResistance * BallPhysics.Gravity;
        double distance = Table.MaxX;
        double arrivalSpeed = Math.Sqrt(v0 * v0 - 2.0 * decel * distance);
        double arrivalTime = (v0 - arrivalSpeed) / decel;

        IReadOnlyList<CushionHit> hits = TablePhysics.CushionHits(Table, start);
        Assert.Equal(Cushion.PlusX, hits[0].Cushion);
        Assert.Equal(arrivalTime, hits[0].Time, 9);
        Assert.Equal(arrivalSpeed, hits[0].ImpactSpeed, 9);
        Assert.Equal(Table.MaxX, hits[0].Position.X, 12);

        BallState after = TablePhysics.StateAt(Table, start, arrivalTime + 1e-9);
        Assert.Equal(-E * arrivalSpeed, after.Velocity.X, 6);
        Assert.Equal(0.0, after.Velocity.Z, 12);
        Assert.Equal(MotionState.Rolling, after.Motion);
        Assert.Equal(0.0, after.Position.Z, 12);
    }

    // ---- An angled ball keeps its speed along the cushion ----
    [Fact]
    public void AngledBall_KeepsSpeedAlongCushion_AndReversesSpeedIntoIt()
    {
        BallState start = BallPhysics.Strike(3.0, 0.0, 0.4, 0.6);
        CushionHit hit = TablePhysics.CushionHits(Table, start)[0];
        Assert.Equal(Cushion.PlusZ, hit.Cushion);

        BallState before = TablePhysics.StateAt(Table, start, hit.Time - 1e-9);
        BallState after = TablePhysics.StateAt(Table, start, hit.Time + 1e-9);

        Assert.Equal(before.Velocity.X, after.Velocity.X, 6);       // along the cushion: unchanged
        Assert.Equal(-E * before.Velocity.Z, after.Velocity.Z, 6);  // into the cushion: reversed, 80%
        Assert.Equal(MotionState.Rolling, after.Motion);
    }

    // ---- A sliding ball bounces too, and side spin is untouched ----
    [Fact]
    public void SlidingBallWithSide_Bounces_AndKeepsItsSideSpin()
    {
        BallState start = BallPhysics.Strike(6.0, 0.3, 0.0, 0.0, new Vec2(Table.MaxX - 0.2, 0.0));
        CushionHit hit = TablePhysics.CushionHits(Table, start)[0];

        BallState before = TablePhysics.StateAt(Table, start, hit.Time - 1e-9);
        BallState after = TablePhysics.StateAt(Table, start, hit.Time + 1e-9);

        Assert.Equal(MotionState.Sliding, before.Motion);
        Assert.Equal(-E * before.Velocity.X, after.Velocity.X, 6);
        Assert.Equal(before.AngularVelocity.Y, after.AngularVelocity.Y, 6);
        Assert.True(after.Velocity.X < 0);
    }

    // ---- Until the first cushion, the table changes nothing ----
    [Fact]
    public void BeforeTheFirstCushion_MotionIsIdenticalToOpenCloth()
    {
        BallState start = BallPhysics.Strike(4.0, 0.2, -0.3, 0.4);
        double firstHit = TablePhysics.CushionHits(Table, start)[0].Time;

        foreach (double fraction in new[] { 0.0, 0.1, 0.5, 0.9, 0.999 })
        {
            double t = firstHit * fraction;
            AssertClose(BallPhysics.StateAt(start, t), TablePhysics.StateAt(Table, start, t), 1e-12);
        }
    }

    [Fact]
    public void GentleShot_NeverReachesACushion()
    {
        BallState start = BallPhysics.Strike(0.3, 0.0, 0.0, 1.0);
        Assert.Empty(TablePhysics.CushionHits(Table, start));
        Assert.Equal(BallPhysics.TimeToRest(start), TablePhysics.TimeToRest(Table, start), 9);
    }

    // ---- Awkward cases ----

    [Fact]
    public void ShotIntoTheExactCorner_BouncesOffBothCushions()
    {
        // Aim precisely at the corner from the middle of the table.
        double angle = Math.Atan2(Table.MaxZ, Table.MaxX);
        BallState start = BallPhysics.Strike(4.0, 0.0, 0.4, angle);

        IReadOnlyList<CushionHit> hits = TablePhysics.CushionHits(Table, start);
        Assert.True(hits.Count >= 2);
        Assert.Equal(hits[0].Time, hits[1].Time, 9);
        Assert.NotEqual(hits[0].Cushion, hits[1].Cushion);

        BallState after = TablePhysics.StateAt(Table, start, hits[1].Time + 0.01);
        Assert.True(after.Velocity.X < 0 && after.Velocity.Z < 0); // heading back out of the corner
        Assert.True(Table.Contains(after.Position));
    }

    [Fact]
    public void BallRunningAlongACushion_StaysOnIt_WithoutBouncingOffIt()
    {
        var onCushion = new Vec2(0.0, Table.MaxZ);
        BallState start = BallPhysics.Strike(1.0, 0.0, 0.4, 0.0, onCushion);

        IReadOnlyList<CushionHit> hits = TablePhysics.CushionHits(Table, start);
        Assert.DoesNotContain(hits, h => h.Cushion == Cushion.PlusZ);

        BallState later = TablePhysics.StateAt(Table, start, 1.0);
        Assert.Equal(Table.MaxZ, later.Position.Z, 12);
        Assert.True(later.Position.X > 0.9);
    }

    [Fact]
    public void ExtremeSpinDrivingTheBallBackIntoACushion_StillSettles()
    {
        // A made-up state with far more back spin than any real shot, so the spin keeps
        // dragging the ball back into the cushion. It must still settle, not bounce forever.
        var start = new BallState(
            new Vec2(Table.MaxX - 0.01, 0.0),
            new Vec2(0.5, 0.0),
            new Vec3(0.0, 0.0, 400.0),
            MotionState.Sliding);

        IReadOnlyList<CushionHit> hits = TablePhysics.CushionHits(Table, start);
        Assert.True(hits.Count > 3);
        Assert.True(hits.Count < 1000);

        double restTime = TablePhysics.TimeToRest(Table, start);
        BallState end = TablePhysics.StateAt(Table, start, restTime + 1e-9);
        Assert.Equal(MotionState.Stationary, end.Motion);
        Assert.True(Table.Contains(end.Position));

        double previous = BallPhysics.KineticEnergy(start);
        for (int i = 1; i <= 5000; i++)
        {
            double energy = BallPhysics.KineticEnergy(TablePhysics.StateAt(Table, start, restTime * i / 5000));
            Assert.True(energy <= previous * (1 + 1e-12));
            previous = energy;
        }
    }

    [Fact]
    public void BallStartingOffTheTable_IsRejected()
    {
        BallState start = BallPhysics.Strike(1.0, 0.0, 0.0, 0.0, new Vec2(5.0, 0.0));
        Assert.Throws<ArgumentException>(() => TablePhysics.StateAt(Table, start, 1.0));
    }

    private static void AssertClose(BallState expected, BallState actual, double tolerance)
    {
        Assert.Equal(expected.Motion, actual.Motion);
        Assert.InRange(actual.Position.X, expected.Position.X - tolerance, expected.Position.X + tolerance);
        Assert.InRange(actual.Position.Z, expected.Position.Z - tolerance, expected.Position.Z + tolerance);
        Assert.InRange(actual.Velocity.X, expected.Velocity.X - tolerance, expected.Velocity.X + tolerance);
        Assert.InRange(actual.Velocity.Z, expected.Velocity.Z - tolerance, expected.Velocity.Z + tolerance);
        double spinTolerance = tolerance / BallPhysics.Radius;
        Assert.InRange(actual.AngularVelocity.X, expected.AngularVelocity.X - spinTolerance, expected.AngularVelocity.X + spinTolerance);
        Assert.InRange(actual.AngularVelocity.Y, expected.AngularVelocity.Y - spinTolerance, expected.AngularVelocity.Y + spinTolerance);
        Assert.InRange(actual.AngularVelocity.Z, expected.AngularVelocity.Z - spinTolerance, expected.AngularVelocity.Z + spinTolerance);
    }
}
