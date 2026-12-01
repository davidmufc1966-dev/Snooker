namespace SnookerPhysics;

/// <summary>
/// Sets up the 22 balls in their starting places for a frame of snooker.
/// The baulk end (where the cue ball starts) is at negative X; the reds are at positive X.
/// </summary>
public static class Rack
{
    // Positions of the balls in the list returned by Standard().
    public const int CueBall = 0;
    public const int Yellow = 1;
    public const int Green = 2;
    public const int Brown = 3;
    public const int Blue = 4;
    public const int Pink = 5;
    public const int Black = 6;
    public const int FirstRed = 7;
    public const int RedCount = 15;
    public const int BallCount = FirstRed + RedCount;

    /// <summary>Distance of the baulk line from the baulk cushion, in metres.</summary>
    public const double BaulkLineDistance = 0.737;

    /// <summary>Radius of the "D", in metres.</summary>
    public const double DRadius = 0.292;

    /// <summary>Distance of the black spot from the top cushion, in metres.</summary>
    public const double BlackSpotDistance = 0.324;

    /// <summary>The small gap left between the pink and the front red, in metres.</summary>
    public const double PinkToRedGap = 0.0005;

    /// <summary>A readable name for the ball at the given position in the list.</summary>
    public static string Name(int ball) => ball switch
    {
        CueBall => "Cue ball",
        Yellow => "Yellow",
        Green => "Green",
        Brown => "Brown",
        Blue => "Blue",
        Pink => "Pink",
        Black => "Black",
        _ => $"Red {ball - FirstRed + 1}",
    };

    /// <summary>
    /// All 22 balls at rest in their starting places. The cue ball goes where you say,
    /// or on the baulk line between the brown and the yellow if you do not.
    /// </summary>
    public static BallState[] Standard(Table table, Vec2? cueBall = null)
    {
        double baulkX = -table.Length / 2.0 + BaulkLineDistance;
        double pinkX = table.Length / 4.0;
        double blackX = table.Length / 2.0 - BlackSpotDistance;

        var balls = new BallState[BallCount];
        balls[CueBall] = BallState.AtRest(cueBall ?? new Vec2(baulkX, DRadius / 2.0));
        balls[Yellow] = BallState.AtRest(new Vec2(baulkX, DRadius));
        balls[Green] = BallState.AtRest(new Vec2(baulkX, -DRadius));
        balls[Brown] = BallState.AtRest(new Vec2(baulkX, 0.0));
        balls[Blue] = BallState.AtRest(new Vec2(0.0, 0.0));
        balls[Pink] = BallState.AtRest(new Vec2(pinkX, 0.0));
        balls[Black] = BallState.AtRest(new Vec2(blackX, 0.0));

        // The reds: a triangle of five rows, all touching, with its point just behind the pink.
        double diameter = 2.0 * BallPhysics.Radius;
        double frontRedX = pinkX + diameter + PinkToRedGap;
        double rowSpacing = Math.Sqrt(3.0) * BallPhysics.Radius;

        int next = FirstRed;
        for (int row = 0; row < 5; row++)
        {
            for (int place = 0; place <= row; place++)
            {
                double x = frontRedX + row * rowSpacing;
                double z = (place - row / 2.0) * diameter;
                balls[next++] = BallState.AtRest(new Vec2(x, z));
            }
        }

        return balls;
    }
}
