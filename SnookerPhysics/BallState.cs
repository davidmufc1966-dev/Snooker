namespace SnookerPhysics;

/// <summary>What the ball is doing right now.</summary>
public enum MotionState
{
    /// <summary>Moving, with the bottom of the ball skidding across the cloth.</summary>
    Sliding,

    /// <summary>Moving, with the bottom of the ball gripping the cloth (no skid).</summary>
    Rolling,

    /// <summary>Not travelling any more, but still turning on the spot from left-over side spin.</summary>
    Spinning,

    /// <summary>Completely at rest: not travelling and not turning.</summary>
    Stationary,

    /// <summary>In a pocket and out of play. Other balls ignore it.</summary>
    Potted,
}

/// <summary>
/// A snapshot of the ball at one instant.
/// Position is in metres, velocity in metres per second, spin in radians per second.
/// </summary>
public readonly record struct BallState(
    Vec2 Position,
    Vec2 Velocity,
    Vec3 AngularVelocity,
    MotionState Motion)
{
    /// <summary>A ball sitting still at the given position.</summary>
    public static BallState AtRest(Vec2 position) =>
        new(position, Vec2.Zero, Vec3.Zero, MotionState.Stationary);

    /// <summary>How fast the ball is travelling, in metres per second.</summary>
    public double Speed => Velocity.Length;
}
