using SnookerPhysics;
using Xunit;

namespace SnookerPhysics.Tests;

public class BallPhysicsTests
{
    // A spread of different shots used by the "always" tests:
    // (speed, horizontal tip offset, vertical tip offset, aim angle in radians)
    public static IEnumerable<object[]> AssortedShots() => new[]
    {
        new object[] { 2.0, 0.0, 0.0, 0.0 },    // plain centre-ball
        new object[] { 0.3, 0.0, 0.0, 1.0 },    // gentle, at an angle
        new object[] { 5.0, 0.0, 0.4, 0.0 },    // top spin that rolls straight away
        new object[] { 3.0, 0.0, 0.5, 2.5 },    // heavy top spin
        new object[] { 3.0, 0.0, -0.5, -1.2 },  // screw back
        new object[] { 1.0, 0.0, -1.0, 0.0 },   // most extreme back spin possible
        new object[] { 2.5, 0.5, 0.0, 0.7 },    // side spin only
        new object[] { 0.2, 0.6, 0.0, 0.0 },    // slow with lots of side: spins on the spot at the end
        new object[] { 4.0, -0.3, 0.3, 4.0 },   // mixture
        new object[] { 4.0, 0.3, -0.4, 5.5 },   // mixture
        new object[] { 0.0, 0.0, 0.0, 0.0 },    // not hit at all
    };

    // ---- Test 1 ----
    [Theory]
    [InlineData(0.5)]
    [InlineData(2.0)]
    [InlineData(6.0)]
    public void CentreStrike_EndsSlidingAtFiveSeventhsSpeed_ThenRollsWithoutSlip(double v0)
    {
        BallState start = BallPhysics.Strike(v0);
        double slideTime = BallPhysics.SlidingDuration(start);

        Assert.Equal(MotionState.Sliding, start.Motion);
        Assert.Equal(MotionState.Sliding, BallPhysics.StateAt(start, slideTime * 0.999).Motion);

        BallState atEnd = BallPhysics.StateAt(start, slideTime);
        Assert.Equal(5.0 / 7.0 * v0, atEnd.Speed, 12);
        Assert.Equal(MotionState.Rolling, atEnd.Motion);
        Assert.Equal(0.0, BallPhysics.ContactVelocity(atEnd).Length, 12);

        // Still rolling cleanly a little later.
        BallState later = BallPhysics.StateAt(start, slideTime + 0.5);
        Assert.Equal(MotionState.Rolling, later.Motion);
        Assert.Equal(0.0, BallPhysics.ContactVelocity(later).Length, 12);

        // The speed approaches 5/7 smoothly from the sliding side too (no sudden jump).
        BallState justBefore = BallPhysics.StateAt(start, slideTime * (1 - 1e-9));
        Assert.Equal(5.0 / 7.0 * v0, justBefore.Speed, 6);
    }

    // ---- Test 2 ----
    [Theory]
    [InlineData(0.5)]
    [InlineData(2.0)]
    [InlineData(6.0)]
    public void CentreStrike_SlidingDurationMatchesFormula(double v0)
    {
        BallState start = BallPhysics.Strike(v0);
        double expected = 2.0 * v0 / (7.0 * BallPhysics.SlidingFriction * BallPhysics.Gravity);

        Assert.Equal(expected, BallPhysics.SlidingDuration(start), 12);

        // And the ball really does change behaviour at that moment.
        Assert.Equal(MotionState.Sliding, BallPhysics.StateAt(start, expected - 1e-6).Motion);
        Assert.Equal(MotionState.Rolling, BallPhysics.StateAt(start, expected + 1e-6).Motion);
    }

    // ---- Test 3 ----
    [Theory]
    [MemberData(nameof(AssortedShots))]
    public void BallAlwaysEndsStationary_AndEnergyNeverIncreases(double speed, double side, double height, double angle)
    {
        BallState start = BallPhysics.Strike(speed, side, height, angle);
        double restTime = BallPhysics.TimeToRest(start);

        // Ends completely at rest, and stays there.
        foreach (double t in new[] { restTime, restTime + 1.0, restTime * 10 + 100.0 })
        {
            BallState end = BallPhysics.StateAt(start, t);
            Assert.Equal(MotionState.Stationary, end.Motion);
            Assert.Equal(Vec2.Zero, end.Velocity);
            Assert.Equal(Vec3.Zero, end.AngularVelocity);
            Assert.Equal(0.0, BallPhysics.KineticEnergy(end));
        }

        // Check the energy at 5,000 moments from the strike to just past the stop.
        const int samples = 5000;
        double previous = BallPhysics.KineticEnergy(start);
        double slack = previous * 1e-12; // allowance for rounding in the last decimal places
        for (int i = 1; i <= samples; i++)
        {
            double t = (restTime + 0.5) * i / samples;
            double energy = BallPhysics.KineticEnergy(BallPhysics.StateAt(start, t));
            Assert.True(energy <= previous + slack, $"Energy rose at t={t}: {previous} -> {energy}");
            previous = energy;
        }
    }

    // ---- Test 4 ----
    [Theory]
    [MemberData(nameof(AssortedShots))]
    public void SameInputAlwaysGivesIdenticalOutput(double speed, double side, double height, double angle)
    {
        BallState firstStrike = BallPhysics.Strike(speed, side, height, angle);
        BallState secondStrike = BallPhysics.Strike(speed, side, height, angle);
        Assert.Equal(firstStrike, secondStrike);

        foreach (double t in new[] { 0.0, 0.01, 0.1, 0.37, 1.0, 5.0, 60.0 })
        {
            BallState a = BallPhysics.StateAt(firstStrike, t);
            BallState b = BallPhysics.StateAt(secondStrike, t);
            Assert.Equal(a, b); // exact match, digit for digit
        }
    }

    // ---- A few extra sanity checks ----

    [Fact]
    public void StateAtTimeZero_IsTheStrikeItself()
    {
        BallState start = BallPhysics.Strike(2.0, 0.2, -0.3, 0.5);
        Assert.Equal(start, BallPhysics.StateAt(start, 0.0));
    }

    [Fact]
    public void CentreStrike_TravelsTheDistanceTheTextbookSays()
    {
        const double v0 = 2.0;
        double g = BallPhysics.Gravity;
        double slideDistance = 12.0 * v0 * v0 / (49.0 * BallPhysics.SlidingFriction * g);
        double rollSpeed = 5.0 / 7.0 * v0;
        double rollDistance = rollSpeed * rollSpeed / (2.0 * BallPhysics.RollingResistance * g);

        BallState start = BallPhysics.Strike(v0);
        BallState end = BallPhysics.StateAt(start, BallPhysics.TimeToRest(start));

        Assert.Equal(slideDistance + rollDistance, end.Position.X, 9);
        Assert.Equal(0.0, end.Position.Z, 12);
    }

    [Fact]
    public void HittingAtTwoFifthsAboveCentre_RollsImmediately()
    {
        BallState start = BallPhysics.Strike(3.0, 0.0, 0.4);
        Assert.Equal(MotionState.Rolling, start.Motion);
        Assert.Equal(0.0, BallPhysics.SlidingDuration(start));
    }

    [Fact]
    public void BackSpin_SlowsTheBallMore_TopSpinLess()
    {
        // With no other ball to hit, back spin cannot bring the ball back - it just
        // robs more speed while sliding. The rolling speed works out as 5/7 x v0 x (1 + height).
        const double v0 = 2.0;
        foreach (double height in new[] { -0.6, -0.2, 0.0, 0.2, 0.6 })
        {
            BallState start = BallPhysics.Strike(v0, 0.0, height);
            BallState rolling = BallPhysics.StateAt(start, BallPhysics.SlidingDuration(start));
            Assert.Equal(5.0 / 7.0 * v0 * (1.0 + height), rolling.Velocity.X, 12);
        }
    }

    [Fact]
    public void Strike_RejectsImpossibleInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BallPhysics.Strike(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BallPhysics.Strike(1.0, 0.9, 0.9));
    }
}
