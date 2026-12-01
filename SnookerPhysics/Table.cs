namespace SnookerPhysics;

/// <summary>
/// The rectangle of cloth between the four cushions. Sizes are in metres.
/// The middle of the table is position (0, 0). X runs along the length, Z across the width.
///
/// There are six pockets: one at each corner and one in the middle of each long side.
/// Each pocket is a gap in the cushion. A ball that reaches the cushion inside a gap
/// drops in instead of bouncing. "Reach" is how far along the cushion from the pocket's
/// centre point the gap extends: for a corner pocket it is measured from the corner along
/// each of the two cushions; for a middle pocket it extends that far either side of
/// centre. A reach of zero means no pocket.
/// </summary>
public readonly record struct Table(
    double Length,
    double Width,
    double CornerPocketReach = 0.075,
    double MiddlePocketReach = 0.035)
{
    /// <summary>A full-size snooker table: 3.569 m by 1.778 m between the cushion faces, with pockets.</summary>
    public static readonly Table Standard = new(3.569, 1.778);

    /// <summary>The same table with the pockets filled in (four plain cushions).</summary>
    public Table WithoutPockets() => this with { CornerPocketReach = 0.0, MiddlePocketReach = 0.0 };

    /// <summary>All six pockets, in a fixed order.</summary>
    public static readonly IReadOnlyList<Pocket> AllPockets = new[]
    {
        Pocket.BottomLeft, Pocket.BottomRight, Pocket.MiddleLeft,
        Pocket.MiddleRight, Pocket.TopLeft, Pocket.TopRight,
    };

    /// <summary>
    /// The centre point of a pocket. Corner pockets sit exactly on the corner where two
    /// cushion faces would meet; middle pockets sit on the cushion face half-way along.
    /// </summary>
    public Vec2 PocketCentre(Pocket pocket) => pocket switch
    {
        Pocket.BottomLeft => new Vec2(-Length / 2.0, -Width / 2.0),
        Pocket.BottomRight => new Vec2(-Length / 2.0, Width / 2.0),
        Pocket.MiddleLeft => new Vec2(0.0, -Width / 2.0),
        Pocket.MiddleRight => new Vec2(0.0, Width / 2.0),
        Pocket.TopLeft => new Vec2(Length / 2.0, -Width / 2.0),
        Pocket.TopRight => new Vec2(Length / 2.0, Width / 2.0),
        _ => throw new ArgumentOutOfRangeException(nameof(pocket)),
    };

    /// <summary>How far along the cushion (metres) the pocket's gap extends from its centre point.</summary>
    public double PocketReach(Pocket pocket) =>
        pocket is Pocket.MiddleLeft or Pocket.MiddleRight ? MiddlePocketReach : CornerPocketReach;

    /// <summary>
    /// A ball has just reached the given cushion at the given position. If that spot is
    /// inside a pocket's gap, say which pocket; otherwise return null (it will bounce).
    /// </summary>
    public Pocket? PocketAt(Cushion cushion, Vec2 position)
    {
        bool endCushion = cushion is Cushion.PlusX or Cushion.MinusX;

        // How far along this cushion the ball is from the nearest corner.
        double fromCorner = endCushion
            ? Width / 2.0 - Math.Abs(position.Z)
            : Length / 2.0 - Math.Abs(position.X);

        if (fromCorner < CornerPocketReach)
        {
            bool top = endCushion ? cushion == Cushion.PlusX : position.X > 0;
            bool right = endCushion ? position.Z > 0 : cushion == Cushion.PlusZ;
            return top
                ? (right ? Pocket.TopRight : Pocket.TopLeft)
                : (right ? Pocket.BottomRight : Pocket.BottomLeft);
        }

        if (!endCushion && Math.Abs(position.X) < MiddlePocketReach)
            return cushion == Cushion.PlusZ ? Pocket.MiddleRight : Pocket.MiddleLeft;

        return null;
    }

    /// <summary>
    /// The furthest the CENTRE of the ball can get from the middle of the table along X.
    /// It is half the length minus the ball's radius, because the ball's edge touches the cushion.
    /// </summary>
    public double MaxX => Length / 2.0 - BallPhysics.Radius;

    /// <summary>The furthest the centre of the ball can get from the middle of the table along Z.</summary>
    public double MaxZ => Width / 2.0 - BallPhysics.Radius;

    /// <summary>True if a ball centred at this position fits on the table.</summary>
    public bool Contains(Vec2 position, double tolerance = 1e-9) =>
        Math.Abs(position.X) <= MaxX + tolerance && Math.Abs(position.Z) <= MaxZ + tolerance;
}

/// <summary>
/// Names for the six pockets, as seen by a player standing at the baulk end (the end the
/// cue ball starts from, negative X) and looking up the table towards the black.
/// "Bottom" is the baulk end, "Top" is the black end. Left is negative Z, right is positive Z.
/// </summary>
public enum Pocket
{
    BottomLeft,
    BottomRight,
    MiddleLeft,
    MiddleRight,
    TopLeft,
    TopRight,
}

/// <summary>Names for the four cushions.</summary>
public enum Cushion
{
    /// <summary>The cushion at the far end of the length (largest X).</summary>
    PlusX,

    /// <summary>The cushion at the near end of the length (smallest X).</summary>
    MinusX,

    /// <summary>The side cushion at the largest Z.</summary>
    PlusZ,

    /// <summary>The side cushion at the smallest Z.</summary>
    MinusZ,
}

/// <summary>
/// A record of one bounce: when it happened, which cushion, where the ball was,
/// and how fast the ball was moving into the cushion (useful later for sound effects).
/// </summary>
public readonly record struct CushionHit(double Time, Cushion Cushion, Vec2 Position, double ImpactSpeed);
