namespace SnookerPhysics;

/// <summary>
/// The rectangle of cloth between the four cushions. Sizes are in metres.
/// The middle of the table is position (0, 0). X runs along the length, Z across the width.
/// There are no pockets yet.
/// </summary>
public readonly record struct Table(double Length, double Width)
{
    /// <summary>A full-size snooker table: 3.569 m by 1.778 m between the cushion faces.</summary>
    public static readonly Table Standard = new(3.569, 1.778);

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
