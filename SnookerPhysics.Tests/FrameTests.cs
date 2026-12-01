using SnookerPhysics;
using SnookerRules;
using Xunit;

namespace SnookerPhysics.Tests;

/// <summary>Tests of a whole frame: real shots through the physics, then the rules applied.</summary>
public class FrameTests
{
    private static readonly Table Table = Table.Standard;
    private static readonly BallState[] Spots = Rack.Standard(Table);
    private const double Diameter = 2.0 * BallPhysics.Radius;
    private const int Red1 = Rack.FirstRed;
    private const int Red2 = Rack.FirstRed + 1;

    private static readonly BallState OffTable = new(new Vec2(0, 0), Vec2.Zero, Vec3.Zero, MotionState.Potted);

    // A handy place for a ball that is about to be potted in the top-right pocket.
    // (Chosen so that the cue ball's path to it does not cross any of the colour spots.)
    private static readonly Vec2 Sitter = new(1.5, 0.6);

    /// <summary>A table with only the listed balls on it; everything else has already been potted.</summary>
    private static BallState[] Layout(params (int Ball, Vec2 Position)[] onTable)
    {
        var balls = Enumerable.Repeat(OffTable, Rack.BallCount).ToArray();
        foreach ((int ball, Vec2 position) in onTable) balls[ball] = BallState.AtRest(position);
        return balls;
    }

    private static Vec2 Spot(int colour) => Spots[colour].Position;

    /// <summary>Where to put the cue ball for a dead-straight pot of a ball at <paramref name="target"/>.</summary>
    private static Vec2 StraightBehind(Vec2 target, Pocket pocket)
    {
        double angle = AngleTo(target, Table.PocketCentre(pocket));
        return new Vec2(target.X - 0.5 * Math.Cos(angle), target.Z - 0.5 * Math.Sin(angle));
    }

    private static double AngleTo(Vec2 from, Vec2 to) => Math.Atan2(to.Z - from.Z, to.X - from.X);

    /// <summary>The direction to hit the cue ball so that <paramref name="ball"/> goes to the pocket ("ghost ball" aiming).</summary>
    private static double AimPot(Frame frame, int ball, Pocket pocket)
    {
        Vec2 target = frame.Balls[ball].Position;
        double toPocket = AngleTo(target, Table.PocketCentre(pocket));
        var ghost = new Vec2(target.X - Diameter * Math.Cos(toPocket), target.Z - Diameter * Math.Sin(toPocket));
        return AngleTo(frame.Balls[Rack.CueBall].Position, ghost);
    }

    /// <summary>A gentle screw shot that pots <paramref name="ball"/> and keeps the cue ball on the table.</summary>
    private static ShotResult Pot(Frame frame, int ball, Pocket pocket = Pocket.TopRight, int? nominate = null) =>
        frame.PlayShot(2.0, AimPot(frame, ball, pocket), 0.0, -0.3, nominate);

    // ---- The start of a frame ----

    [Fact]
    public void NewFrame_HasEverythingInPlace()
    {
        Frame frame = Frame.Start();
        Assert.Equal(22, frame.Balls.Count);
        Assert.Equal(15, frame.RedsRemaining);
        Assert.Equal(new[] { 0, 0 }, frame.Scores);
        Assert.Equal(0, frame.CurrentPlayer);
        Assert.Equal(BallOn.Red, frame.BallOn);
        Assert.True(frame.CueBallInHand);
        Assert.False(frame.IsOver);
        Assert.Null(frame.Winner);
    }

    [Fact]
    public void BreakOff_ThatPotsNothing_PassesTheTurn()
    {
        Frame frame = Frame.Start();
        double angle = AngleTo(frame.Balls[Rack.CueBall].Position, frame.Balls[Rack.BallCount - 1].Position);
        ShotResult result = frame.PlayShot(5.0, angle);

        Assert.False(result.Ruling.IsFoul);
        Assert.True(SnookerBall.IsRed(result.Ruling.FirstBallHit!.Value));
        Assert.Equal(new[] { 0, 0 }, frame.Scores);
        Assert.Equal(1, frame.CurrentPlayer);
        Assert.Equal(BallOn.Red, frame.BallOn);
        Assert.False(frame.CueBallInHand);
        Assert.Equal(15, frame.RedsRemaining);
    }

    // ---- Fouls ----

    [Fact]
    public void MissingEverything_GivesFourToTheOpponent()
    {
        Frame frame = Frame.Start();
        ShotResult result = frame.PlayShot(0.2, Math.PI); // a gentle roll back towards the baulk cushion

        Assert.True(result.Ruling.IsFoul);
        Assert.Equal(4, result.Ruling.Penalty);
        Assert.Equal(new[] { 0, 4 }, frame.Scores);
        Assert.Equal(1, frame.CurrentPlayer);
        Assert.Contains("FOUL", result.Description);
    }

    [Fact]
    public void HittingTheBlueFirst_WhenOnAReds_GivesFive()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, new Vec2(-0.3, 0.0)),
            (Rack.Blue, Spot(Rack.Blue)),
            (Red1, new Vec2(1.0, 0.5))));

        ShotResult result = frame.PlayShot(1.0, 0.0);

        Assert.True(result.Ruling.IsFoul);
        Assert.Equal(Rack.Blue, result.Ruling.FirstBallHit);
        Assert.Equal(new[] { 0, 5 }, frame.Scores);
        Assert.Equal(1, frame.CurrentPlayer);
    }

    [Fact]
    public void InOff_IsAFoul_ColourIsRespotted_AndCueBallGoesBackInTheD()
    {
        // The player is on a colour and follows the black into the pocket.
        Vec2 blackSpot = Spot(Rack.Black);
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(blackSpot, Pocket.TopRight)),
            (Rack.Black, blackSpot),
            (Red1, new Vec2(0.0, -0.5))),
            colourOfChoice: true);

        ShotResult result = frame.PlayShot(3.0, AimPot(frame, Rack.Black, Pocket.TopRight), 0.0, 0.6);

        Assert.True(result.Ruling.IsFoul);
        Assert.Contains(Rack.CueBall, result.Ruling.Potted);
        Assert.Contains(Rack.Black, result.Ruling.Potted);
        Assert.Equal(7, result.Ruling.Penalty);
        Assert.Equal(new[] { 0, 7 }, frame.Scores);

        Assert.Equal(blackSpot, frame.Balls[Rack.Black].Position);          // black back on its spot
        Assert.Equal(MotionState.Stationary, frame.Balls[Rack.Black].Motion);
        Assert.True(frame.CueBallInHand);
        Assert.Equal(MotionState.Stationary, frame.Balls[Rack.CueBall].Motion);
        Assert.True(frame.CanPlaceCueBall(frame.Balls[Rack.CueBall].Position, out _)); // it is inside the D
        Assert.Equal(1, frame.CurrentPlayer);
        Assert.Equal(BallOn.Red, frame.BallOn);
    }

    // ---- Scoring: red, then colour ----

    [Fact]
    public void PotARed_ThenTheBlack_ScoresEight_AndTheBlackComesBack()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Red1, Sitter),
            (Red2, new Vec2(-0.5, -0.5)),
            (Rack.Black, Spot(Rack.Black))));

        ShotResult first = Pot(frame, Red1);
        Assert.False(first.Ruling.IsFoul, first.Description);
        Assert.Equal(new[] { 1, 0 }, frame.Scores);
        Assert.Equal(1, frame.CurrentBreak);
        Assert.Equal(0, frame.CurrentPlayer);              // still at the table
        Assert.Equal(BallOn.AnyColour, frame.BallOn);
        Assert.Equal(1, frame.RedsRemaining);

        ShotResult second = Pot(frame, Rack.Black, Pocket.TopLeft, nominate: Rack.Black);
        Assert.False(second.Ruling.IsFoul, second.Description);
        Assert.Equal(new[] { 8, 0 }, frame.Scores);
        Assert.Equal(8, frame.CurrentBreak);
        Assert.Equal(0, frame.CurrentPlayer);
        Assert.Equal(BallOn.Red, frame.BallOn);            // back on a red
        Assert.Equal(Spot(Rack.Black), frame.Balls[Rack.Black].Position);
        Assert.Equal(MotionState.Stationary, frame.Balls[Rack.Black].Motion);
        Assert.Equal(MotionState.Potted, frame.Balls[Red1].Motion); // reds never come back
    }

    [Fact]
    public void MissingAfterAScore_EndsTheBreak_AndPassesTheTurn()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Red1, Sitter),
            (Red2, new Vec2(-0.5, -0.5)),
            (Rack.Black, Spot(Rack.Black))));

        Pot(frame, Red1);
        // Now just nudge the black without potting it.
        ShotResult result = frame.PlayShot(0.8, AngleTo(frame.Balls[Rack.CueBall].Position, Spot(Rack.Black)));

        Assert.False(result.Ruling.IsFoul, result.Description);
        Assert.Equal(new[] { 1, 0 }, frame.Scores);
        Assert.Equal(0, frame.CurrentBreak);
        Assert.Equal(1, frame.CurrentPlayer);
        Assert.Equal(BallOn.Red, frame.BallOn);
    }

    // ---- Re-spotting ----

    [Fact]
    public void Respot_WhenOwnSpotIsTaken_UsesTheHighestFreeSpot()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Rack.Black, Sitter),
            (Red1, Spot(Rack.Black))),          // a red is sitting on the black spot
            colourOfChoice: true);

        ShotResult result = Pot(frame, Rack.Black);
        Assert.False(result.Ruling.IsFoul, result.Description);
        Assert.Equal(7, frame.Scores[0]);
        Assert.Equal(Spot(Rack.Pink), frame.Balls[Rack.Black].Position); // next best: the pink spot
    }

    [Fact]
    public void Respot_WhenEverySpotIsTaken_GoesAsCloseAsPossibleTowardsTheTopCushion()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Rack.Black, Sitter),
            (Red1, Spot(Rack.Black)),
            (Red1 + 1, Spot(Rack.Pink)),
            (Red1 + 2, Spot(Rack.Blue)),
            (Red1 + 3, Spot(Rack.Brown)),
            (Red1 + 4, Spot(Rack.Green)),
            (Red1 + 5, Spot(Rack.Yellow))),
            colourOfChoice: true);

        ShotResult result = Pot(frame, Rack.Black);
        Assert.False(result.Ruling.IsFoul, result.Description);

        Vec2 black = frame.Balls[Rack.Black].Position;
        Assert.Equal(0.0, black.Z, 9);
        Assert.InRange(black.X, Spot(Rack.Black).X + Diameter, Spot(Rack.Black).X + Diameter + 0.001);
    }

    // ---- Placing the cue ball ----

    [Fact]
    public void CueBall_CanBeMovedWithinTheD_OnlyWhileInHand()
    {
        Frame frame = Frame.Start();
        Vec2 brownSpot = Spot(Rack.Brown);

        var good = new Vec2(brownSpot.X - 0.1, 0.1);
        frame.PlaceCueBall(good);
        Assert.Equal(good, frame.Balls[Rack.CueBall].Position);

        Assert.Throws<ArgumentException>(() => frame.PlaceCueBall(new Vec2(0.5, 0.0)));                  // outside the D
        Assert.Throws<ArgumentException>(() => frame.PlaceCueBall(new Vec2(brownSpot.X + 0.05, 0.0)));   // wrong side of the line
        Assert.Throws<ArgumentException>(() => frame.PlaceCueBall(new Vec2(brownSpot.X, 0.01)));         // on top of the brown

        frame.PlayShot(0.2, Math.PI);
        Assert.False(frame.CueBallInHand);
        Assert.Throws<InvalidOperationException>(() => frame.PlaceCueBall(good));
    }

    // ---- The final colours ----

    [Fact]
    public void FinalSequence_PottedColoursStayDown_AndTheNextColourIsOn()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Rack.Yellow, Sitter),
            (Rack.Green, Spot(Rack.Green)),
            (Rack.Brown, Spot(Rack.Brown)),
            (Rack.Blue, Spot(Rack.Blue)),
            (Rack.Pink, Spot(Rack.Pink)),
            (Rack.Black, Spot(Rack.Black))));

        Assert.Equal(BallOn.Colour(Rack.Yellow), frame.BallOn);

        ShotResult result = Pot(frame, Rack.Yellow);
        Assert.False(result.Ruling.IsFoul, result.Description);
        Assert.Equal(2, frame.Scores[0]);
        Assert.Equal(MotionState.Potted, frame.Balls[Rack.Yellow].Motion);
        Assert.Equal(BallOn.Colour(Rack.Green), frame.BallOn);
        Assert.Equal(0, frame.CurrentPlayer);
        Assert.False(frame.IsOver);
    }

    [Fact]
    public void PottingTheFinalBlack_EndsTheFrame()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Rack.Black, Sitter)),
            scorePlayer0: 10, scorePlayer1: 5);

        ShotResult result = Pot(frame, Rack.Black);

        Assert.True(frame.IsOver);
        Assert.Equal(0, frame.Winner);
        Assert.Equal(new[] { 17, 5 }, frame.Scores);
        Assert.Contains("Frame over", result.Description);
        Assert.Throws<InvalidOperationException>(() => frame.PlayShot(1.0, 0.0));
    }

    [Fact]
    public void FoulOnTheFinalBlack_EndsTheFrame_AndCanLoseIt()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, new Vec2(0.0, 0.0)),
            (Rack.Black, Spot(Rack.Black))),
            scorePlayer0: 10, scorePlayer1: 5);

        frame.PlayShot(0.3, Math.PI); // rolls away from the black and hits nothing

        Assert.True(frame.IsOver);
        Assert.Equal(new[] { 10, 12 }, frame.Scores);
        Assert.Equal(1, frame.Winner);
    }

    [Fact]
    public void FinalBlackLeavingScoresLevel_RespotsTheBlack_AndPlayGoesOn()
    {
        Frame frame = Frame.Custom(Table, Layout(
            (Rack.CueBall, StraightBehind(Sitter, Pocket.TopRight)),
            (Rack.Black, Sitter)),
            scorePlayer0: 0, scorePlayer1: 7);

        Pot(frame, Rack.Black);

        Assert.False(frame.IsOver);
        Assert.Equal(new[] { 7, 7 }, frame.Scores);
        Assert.Equal(Spot(Rack.Black), frame.Balls[Rack.Black].Position);
        Assert.Equal(BallOn.Colour(Rack.Black), frame.BallOn);
        Assert.True(frame.CueBallInHand);
        Assert.Equal(1, frame.CurrentPlayer);
    }

    // ---- Trying a shot out on a copy ----

    [Fact]
    public void Clone_IsIndependentOfTheOriginal()
    {
        Frame frame = Frame.Start();
        Frame copy = frame.Clone();

        copy.PlayShot(0.2, Math.PI); // a foul on the copy only

        Assert.Equal(new[] { 0, 4 }, copy.Scores);
        Assert.Equal(1, copy.CurrentPlayer);

        Assert.Equal(new[] { 0, 0 }, frame.Scores);
        Assert.Equal(0, frame.CurrentPlayer);
        Assert.True(frame.CueBallInHand);
        Assert.Equal(Rack.Standard(Table)[Rack.CueBall].Position, frame.Balls[Rack.CueBall].Position);
    }

    // ---- A long, messy frame keeps everything consistent ----

    [Fact]
    public void ManyWildShots_NeverLeaveTheFrameInAnImpossibleState()
    {
        Frame frame = Frame.Start();
        uint seed = 12345; // a fixed starting number, so the "random" shots are the same every run
        double Next() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / (double)(1u << 24); }

        int[] before = { 0, 0 };
        int redsBefore = 15;

        for (int shot = 0; shot < 80 && !frame.IsOver; shot++)
        {
            BallOn ballOn = frame.BallOn;
            ShotResult result = frame.PlayShot(1.0 + 5.0 * Next(), 2.0 * Math.PI * Next(), 0.0, Next() - 0.5);

            // Scores only ever go up, and by a sensible amount.
            for (int p = 0; p < 2; p++)
            {
                Assert.InRange(frame.Scores[p] - before[p], 0, 15);
                before[p] = frame.Scores[p];
            }
            Assert.True(result.Ruling.IsFoul ? result.Ruling.Penalty is >= 4 and <= 7 : result.Ruling.Penalty == 0);

            // Reds never come back.
            Assert.True(frame.RedsRemaining <= redsBefore);
            redsBefore = frame.RedsRemaining;

            // The cue ball is always on the table, and no two balls overlap.
            Assert.NotEqual(MotionState.Potted, frame.Balls[Rack.CueBall].Motion);
            for (int i = 0; i < frame.Balls.Count; i++)
            {
                if (frame.Balls[i].Motion == MotionState.Potted) continue;
                Assert.Equal(MotionState.Stationary, frame.Balls[i].Motion);
                Assert.True(Table.Contains(frame.Balls[i].Position), $"{Rack.Name(i)} is off the table");
                for (int j = i + 1; j < frame.Balls.Count; j++)
                {
                    if (frame.Balls[j].Motion == MotionState.Potted) continue;
                    Assert.True((frame.Balls[j].Position - frame.Balls[i].Position).Length >= Diameter - 1e-6,
                        $"{Rack.Name(i)} and {Rack.Name(j)} overlap after shot {shot}");
                }
            }

            // While reds were on, every colour must be back on the table afterwards.
            if (ballOn.Kind != BallOnKind.Colour)
                for (int colour = Rack.Yellow; colour <= Rack.Black; colour++)
                    Assert.NotEqual(MotionState.Potted, frame.Balls[colour].Motion);
        }
    }
}
