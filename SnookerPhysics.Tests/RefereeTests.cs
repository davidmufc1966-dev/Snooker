using SnookerPhysics;
using SnookerRules;
using Xunit;

namespace SnookerPhysics.Tests;

/// <summary>
/// Tests of the referee on its own. Each test describes a shot as a short list of
/// made-up events ("cue ball hits X", "Y is potted") so no physics is involved.
/// </summary>
public class RefereeTests
{
    private const int Red1 = Rack.FirstRed;
    private const int Red2 = Rack.FirstRed + 1;

    private static ShotEvent Hit(int ball) => new(0.1, ShotEventKind.BallHitsBall, Rack.CueBall, ball, null, 1.0);
    private static ShotEvent Pot(int ball) => new(0.5, ShotEventKind.BallPotted, ball, null, null, 1.0, Pocket.TopRight);
    private static ShotEvent[] Shot(params ShotEvent[] events) => events;

    private static void AssertLegal(Ruling ruling, int points)
    {
        Assert.False(ruling.IsFoul, string.Join(" ", ruling.Reasons));
        Assert.Equal(points, ruling.Points);
        Assert.Equal(0, ruling.Penalty);
        Assert.Empty(ruling.Reasons);
    }

    private static void AssertFoul(Ruling ruling, int penalty)
    {
        Assert.True(ruling.IsFoul);
        Assert.Equal(penalty, ruling.Penalty);
        Assert.Equal(0, ruling.Points);
        Assert.NotEmpty(ruling.Reasons);
    }

    [Fact]
    public void BallValues_AreTheStandardOnes()
    {
        Assert.Equal(1, SnookerBall.Value(Red1));
        Assert.Equal(2, SnookerBall.Value(Rack.Yellow));
        Assert.Equal(3, SnookerBall.Value(Rack.Green));
        Assert.Equal(4, SnookerBall.Value(Rack.Brown));
        Assert.Equal(5, SnookerBall.Value(Rack.Blue));
        Assert.Equal(6, SnookerBall.Value(Rack.Pink));
        Assert.Equal(7, SnookerBall.Value(Rack.Black));
    }

    // ---- When a red is on ----

    [Fact]
    public void RedOn_HitRed_NoPot_IsLegalAndScoresNothing() =>
        AssertLegal(Referee.Judge(BallOn.Red, Shot(Hit(Red1))), 0);

    [Fact]
    public void RedOn_PotRed_ScoresOne() =>
        AssertLegal(Referee.Judge(BallOn.Red, Shot(Hit(Red1), Pot(Red1))), 1);

    [Fact]
    public void RedOn_PotTwoReds_ScoresTwo() =>
        AssertLegal(Referee.Judge(BallOn.Red, Shot(Hit(Red1), Pot(Red1), Pot(Red2))), 2);

    [Fact]
    public void RedOn_HitNothing_IsFoulFour() =>
        AssertFoul(Referee.Judge(BallOn.Red, Shot()), 4);

    [Theory]
    [InlineData(Rack.Yellow, 4)]
    [InlineData(Rack.Green, 4)]
    [InlineData(Rack.Brown, 4)]
    [InlineData(Rack.Blue, 5)]
    [InlineData(Rack.Pink, 6)]
    [InlineData(Rack.Black, 7)]
    public void RedOn_HitColourFirst_IsFoulWorthThatColour_MinimumFour(int colour, int penalty) =>
        AssertFoul(Referee.Judge(BallOn.Red, Shot(Hit(colour))), penalty);

    [Fact]
    public void RedOn_PotRedButCueBallGoesIn_IsFoulFour_AndTheRedDoesNotScore() =>
        AssertFoul(Referee.Judge(BallOn.Red, Shot(Hit(Red1), Pot(Red1), Pot(Rack.CueBall))), 4);

    [Fact]
    public void RedOn_HitRedButPotPink_IsFoulSix() =>
        AssertFoul(Referee.Judge(BallOn.Red, Shot(Hit(Red1), Pot(Rack.Pink))), 6);

    [Fact]
    public void RedOn_PotRedAndBlackTogether_IsFoulSeven() =>
        AssertFoul(Referee.Judge(BallOn.Red, Shot(Hit(Red1), Pot(Red1), Pot(Rack.Black))), 7);

    // ---- After a red: any colour ----

    [Fact]
    public void AnyColour_HitAndPotBlue_ScoresFive_AndBlueCountsAsTheChoice()
    {
        Ruling ruling = Referee.Judge(BallOn.AnyColour, Shot(Hit(Rack.Blue), Pot(Rack.Blue)));
        AssertLegal(ruling, 5);
        Assert.Equal(Rack.Blue, ruling.NominatedColour);
    }

    [Fact]
    public void AnyColour_NominatedBlackButHitBlueFirst_IsFoulSeven() =>
        AssertFoul(Referee.Judge(BallOn.AnyColour, Shot(Hit(Rack.Blue)), nominatedColour: Rack.Black), 7);

    [Fact]
    public void AnyColour_NominatedYellowAndHitNothing_IsFoulFour() =>
        AssertFoul(Referee.Judge(BallOn.AnyColour, Shot(), nominatedColour: Rack.Yellow), 4);

    [Fact]
    public void AnyColour_NothingNominatedAndHitNothing_IsFoulSeven() =>
        AssertFoul(Referee.Judge(BallOn.AnyColour, Shot()), 7);

    [Fact]
    public void AnyColour_HitARedFirst_IsFoulSeven() =>
        AssertFoul(Referee.Judge(BallOn.AnyColour, Shot(Hit(Red1))), 7);

    [Fact]
    public void AnyColour_PotChosenGreenButARedGoesInToo_IsFoulFour() =>
        AssertFoul(Referee.Judge(BallOn.AnyColour, Shot(Hit(Rack.Green), Pot(Rack.Green), Pot(Red1))), 4);

    // ---- The final sequence of colours ----

    [Fact]
    public void GreenOn_PotGreen_ScoresThree() =>
        AssertLegal(Referee.Judge(BallOn.Colour(Rack.Green), Shot(Hit(Rack.Green), Pot(Rack.Green))), 3);

    [Fact]
    public void YellowOn_HitBlackFirst_IsFoulSeven() =>
        AssertFoul(Referee.Judge(BallOn.Colour(Rack.Yellow), Shot(Hit(Rack.Black))), 7);

    [Fact]
    public void PinkOn_CueBallGoesIn_IsFoulSix() =>
        AssertFoul(Referee.Judge(BallOn.Colour(Rack.Pink), Shot(Hit(Rack.Pink), Pot(Rack.CueBall))), 6);

    [Fact]
    public void GreenOn_PotGreenAndBrownTogether_IsFoulFour() =>
        AssertFoul(Referee.Judge(BallOn.Colour(Rack.Green), Shot(Hit(Rack.Green), Pot(Rack.Green), Pot(Rack.Brown))), 4);

    [Fact]
    public void BlackOn_HitNothing_IsFoulSeven() =>
        AssertFoul(Referee.Judge(BallOn.Colour(Rack.Black), Shot()), 7);

    // ---- The referee reports what it saw ----

    [Fact]
    public void Ruling_ReportsFirstBallHitAndEverythingPotted()
    {
        Ruling ruling = Referee.Judge(BallOn.Red, Shot(Hit(Red2), Pot(Red2), Pot(Red1)));
        Assert.Equal(Red2, ruling.FirstBallHit);
        Assert.Equal(new[] { Red2, Red1 }, ruling.Potted);

        Assert.Null(Referee.Judge(BallOn.Red, Shot()).FirstBallHit);
    }
}
