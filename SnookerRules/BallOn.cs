using SnookerPhysics;

namespace SnookerRules;

/// <summary>Facts about the balls that the rules need: what each is worth and what kind it is.</summary>
public static class SnookerBall
{
    /// <summary>Points for potting the ball: red 1, yellow 2, green 3, brown 4, blue 5, pink 6, black 7.</summary>
    public static int Value(int ball) => ball switch
    {
        Rack.CueBall => 0,
        Rack.Yellow => 2,
        Rack.Green => 3,
        Rack.Brown => 4,
        Rack.Blue => 5,
        Rack.Pink => 6,
        Rack.Black => 7,
        _ => 1,
    };

    public static bool IsRed(int ball) => ball >= Rack.FirstRed;

    /// <summary>True for the six colours (yellow to black). The cue ball and reds are not "colours".</summary>
    public static bool IsColour(int ball) => ball >= Rack.Yellow && ball <= Rack.Black;
}

/// <summary>The three situations a player can be in.</summary>
public enum BallOnKind
{
    /// <summary>The player must hit a red first.</summary>
    Red,

    /// <summary>The player has just potted a red and may choose any colour.</summary>
    AnyColour,

    /// <summary>The reds have gone: the player must hit one particular colour.</summary>
    Colour,
}

/// <summary>Which ball the player must hit first (the ball "on").</summary>
public readonly record struct BallOn(BallOnKind Kind, int Ball = -1)
{
    public static readonly BallOn Red = new(BallOnKind.Red);
    public static readonly BallOn AnyColour = new(BallOnKind.AnyColour);

    /// <summary>One particular colour, for example BallOn.Colour(Rack.Yellow).</summary>
    public static BallOn Colour(int ball)
    {
        if (!SnookerBall.IsColour(ball))
            throw new ArgumentOutOfRangeException(nameof(ball), "Must be one of the six colours.");
        return new BallOn(BallOnKind.Colour, ball);
    }

    public override string ToString() => Kind switch
    {
        BallOnKind.Red => "a red",
        BallOnKind.AnyColour => "any colour",
        _ => $"the {Rack.Name(Ball).ToLowerInvariant()}",
    };
}
