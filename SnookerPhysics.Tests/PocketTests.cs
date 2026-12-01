using SnookerPhysics;
using Xunit;

namespace SnookerPhysics.Tests;

public class PocketTests
{
    private static readonly Table Table = Table.Standard;

    private static BallState[] Balls(params BallState[] balls) => balls;

    private static double AngleTo(Vec2 from, Vec2 to) => Math.Atan2(to.Z - from.Z, to.X - from.X);

    /// <summary>
    /// A full table of balls with the cue ball lined up for a straight pot on the black
    /// into the top-right corner pocket.
    /// </summary>
    public static BallState[] PotTheBlack(double speed, double height)
    {
        BallState[] balls = Rack.Standard(Table);
        Vec2 black = balls[Rack.Black].Position;
        Vec2 pocket = Table.PocketCentre(Pocket.TopRight);
        double angle = AngleTo(black, pocket);

        // Put the cue ball half a metre behind the black, on the line through the pocket.
        var cue = new Vec2(black.X - 0.5 * Math.Cos(angle), black.Z - 0.5 * Math.Sin(angle));
        balls[Rack.CueBall] = BallPhysics.Strike(speed, 0.0, height, angle, cue);
        return balls;
    }

    // ---- Where the pockets are ----
    [Fact]
    public void TableHasSixPockets_FourCornersAndTwoMiddles()
    {
        Assert.Equal(6, Table.AllPockets.Count);
        Assert.Equal(new Vec2(Table.Length / 2, Table.Width / 2), Table.PocketCentre(Pocket.TopRight));
        Assert.Equal(new Vec2(-Table.Length / 2, -Table.Width / 2), Table.PocketCentre(Pocket.BottomLeft));
        Assert.Equal(new Vec2(0, Table.Width / 2), Table.PocketCentre(Pocket.MiddleRight));
        Assert.Equal(new Vec2(0, -Table.Width / 2), Table.PocketCentre(Pocket.MiddleLeft));
        Assert.True(Table.PocketRadius(Pocket.TopLeft) > Table.PocketRadius(Pocket.MiddleLeft));
    }

    // ---- A ball aimed at any pocket goes in ----
    [Theory]
    [InlineData(Pocket.BottomLeft)]
    [InlineData(Pocket.BottomRight)]
    [InlineData(Pocket.MiddleLeft)]
    [InlineData(Pocket.MiddleRight)]
    [InlineData(Pocket.TopLeft)]
    [InlineData(Pocket.TopRight)]
    public void BallAimedAtAPocket_IsPottedInThatPocket(Pocket pocket)
    {
        var from = new Vec2(0.3, 0.1);
        BallState ball = BallPhysics.Strike(3.0, 0.0, 0.0, AngleTo(from, Table.PocketCentre(pocket)), from);

        // From a shallow angle the ball may brush the cushion right beside a corner pocket
        // on its way in, so allow at most one cushion touch before the pot.
        IReadOnlyList<ShotEvent> events = Simulation.Events(Table, Balls(ball));
        Assert.InRange(events.Count, 1, 2);
        if (events.Count == 2) Assert.Equal(ShotEventKind.BallHitsCushion, events[0].Kind);
        ShotEvent pot = events[^1];
        Assert.Equal(ShotEventKind.BallPotted, pot.Kind);
        Assert.Equal(pocket, pot.Pocket);
        Assert.Equal(0, pot.Ball);
        Assert.True(pot.ImpactSpeed > 0);

        // Just before: still on the table and moving. Afterwards: potted for good.
        Assert.NotEqual(MotionState.Potted, Simulation.StateAt(Table, Balls(ball), pot.Time - 1e-6)[0].Motion);
        foreach (double t in new[] { pot.Time + 1e-6, pot.Time + 1.0, 1000.0 })
        {
            BallState after = Simulation.StateAt(Table, Balls(ball), t)[0];
            Assert.Equal(MotionState.Potted, after.Motion);
            Assert.Equal(Table.PocketCentre(pocket), after.Position);
            Assert.Equal(0.0, BallPhysics.KineticEnergy(after));
        }

        Assert.Equal(pot.Time, Simulation.TimeToRest(Table, Balls(ball)), 9);
    }

    // ---- The ball is potted exactly when its centre reaches the edge of the catch zone ----
    [Fact]
    public void BallIsPotted_AtTheMomentItReachesTheCatchZone()
    {
        var from = new Vec2(0.0, 0.0);
        Pocket pocket = Pocket.MiddleRight;
        BallState ball = BallPhysics.Strike(2.0, 0.0, 0.4, AngleTo(from, Table.PocketCentre(pocket)), from);

        ShotEvent pot = Simulation.Events(Table, Balls(ball))[0];

        // By hand: a rolling ball covering (distance to pocket centre - pocket radius).
        double decel = BallPhysics.RollingResistance * BallPhysics.Gravity;
        double distance = Table.Width / 2 - Table.PocketRadius(pocket);
        double arrivalSpeed = Math.Sqrt(2.0 * 2.0 - 2.0 * decel * distance);
        Assert.Equal((2.0 - arrivalSpeed) / decel, pot.Time, 9);
        Assert.Equal(arrivalSpeed, pot.ImpactSpeed, 9);
    }

    // ---- A ball that misses bounces off the cushion as before ----
    [Fact]
    public void BallHittingTheCushionAwayFromAPocket_Bounces()
    {
        // Straight at the side cushion, 15 cm along from the middle pocket.
        BallState ball = BallPhysics.Strike(2.0, 0.0, 0.0, Math.PI / 2, new Vec2(0.15, 0.0));
        IReadOnlyList<ShotEvent> events = Simulation.Events(Table, Balls(ball));
        Assert.Equal(ShotEventKind.BallHitsCushion, events[0].Kind);
        Assert.DoesNotContain(events, e => e.Kind == ShotEventKind.BallPotted);
    }

    [Fact]
    public void BallRunningAlongTheCushion_DropsIntoTheCornerPocket()
    {
        var onCushion = new Vec2(1.0, Table.MaxZ);
        BallState ball = BallPhysics.Strike(2.0, 0.0, 0.4, 0.0, onCushion);
        ShotEvent last = Simulation.Events(Table, Balls(ball))[^1];
        Assert.Equal(ShotEventKind.BallPotted, last.Kind);
        Assert.Equal(Pocket.TopRight, last.Pocket);
    }

    [Fact]
    public void BallStoppingShortOfThePocket_IsNotPotted()
    {
        // Rolled gently towards a corner from the middle: it runs out of steam on the way.
        var from = new Vec2(0.0, 0.0);
        BallState ball = BallPhysics.Strike(0.5, 0.0, 0.4, AngleTo(from, Table.PocketCentre(Pocket.TopLeft)), from);
        Assert.Empty(Simulation.Events(Table, Balls(ball)));

        BallState end = Simulation.StateAt(Table, Balls(ball), 100.0)[0];
        Assert.Equal(MotionState.Stationary, end.Motion);
    }

    // ---- Potting one ball with another ----
    [Fact]
    public void StraightPotOnTheBlack_PotsTheBlack_AndScrewKeepsTheCueBallOut()
    {
        BallState[] start = PotTheBlack(2.0, -0.3);
        IReadOnlyList<ShotEvent> events = Simulation.Events(Table, start);

        Assert.Equal(ShotEventKind.BallHitsBall, events[0].Kind);
        Assert.Equal(Rack.CueBall, events[0].Ball);
        Assert.Equal(Rack.Black, events[0].OtherBall);

        ShotEvent pot = Assert.Single(events, e => e.Kind == ShotEventKind.BallPotted);
        Assert.Equal(Rack.Black, pot.Ball);
        Assert.Equal(Pocket.TopRight, pot.Pocket);

        BallState[] end = Simulation.StateAt(Table, start, Simulation.TimeToRest(Table, start) + 1e-6);
        Assert.Equal(MotionState.Potted, end[Rack.Black].Motion);
        Assert.Equal(MotionState.Stationary, end[Rack.CueBall].Motion);
        Assert.Equal(21, end.Count(b => b.Motion == MotionState.Stationary));
    }

    [Fact]
    public void SamePotWithHeavyTopSpin_FollowsTheBlackIn()
    {
        BallState[] start = PotTheBlack(3.0, 0.6);
        List<ShotEvent> pots = Simulation.Events(Table, start).Where(e => e.Kind == ShotEventKind.BallPotted).ToList();

        Assert.Equal(2, pots.Count);
        Assert.Equal(Rack.Black, pots[0].Ball);
        Assert.Equal(Rack.CueBall, pots[1].Ball); // an "in-off": the cue ball follows it in
        Assert.Equal(Pocket.TopRight, pots[1].Pocket);
    }

    // ---- Potted balls are out of play ----
    [Fact]
    public void PottedBalls_AreIgnoredByOtherBalls()
    {
        // A "potted" ball left lying in the cue ball's path must not get in the way.
        var ghost = new BallState(new Vec2(0.5, 0.0), Vec2.Zero, Vec3.Zero, MotionState.Potted);
        BallState cue = BallPhysics.Strike(1.0, 0.0, 0.4);

        BallState[] withGhost = Balls(cue, ghost);
        Assert.DoesNotContain(Simulation.Events(Table, withGhost), e => e.Kind == ShotEventKind.BallHitsBall);

        BallState[] later = Simulation.StateAt(Table, withGhost, 1.0);
        Assert.Equal(ghost, later[1]);
        Assert.Equal(Simulation.StateAt(Table, Balls(cue), 1.0)[0], later[0]);
    }

    [Fact]
    public void TableWithoutPockets_NeverPotsAnything()
    {
        Table noPockets = Table.WithoutPockets();
        var from = new Vec2(0.3, 0.1);
        BallState ball = BallPhysics.Strike(3.0, 0.0, 0.0, AngleTo(from, Table.PocketCentre(Pocket.TopRight)), from);

        IReadOnlyList<ShotEvent> events = Simulation.Events(noPockets, Balls(ball));
        Assert.NotEmpty(events);
        Assert.All(events, e => Assert.Equal(ShotEventKind.BallHitsCushion, e.Kind));
    }
}
