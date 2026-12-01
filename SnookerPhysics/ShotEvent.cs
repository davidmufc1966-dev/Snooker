namespace SnookerPhysics;

/// <summary>The kinds of thing that can happen during a shot.</summary>
public enum ShotEventKind
{
    /// <summary>Two balls collided.</summary>
    BallHitsBall,

    /// <summary>A ball bounced off a cushion.</summary>
    BallHitsCushion,
}

/// <summary>
/// One thing that happened during a shot. Balls are identified by their position in the
/// list you passed in (0 is the first ball, 1 the second, and so on).
/// </summary>
/// <param name="Time">Seconds after the start of the shot.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Ball">The ball involved.</param>
/// <param name="OtherBall">The second ball in a collision, or null for a cushion.</param>
/// <param name="Cushion">The cushion that was hit, or null for a ball collision.</param>
/// <param name="ImpactSpeed">How fast the two things were closing on each other (m/s). Useful for sound volume.</param>
public readonly record struct ShotEvent(
    double Time,
    ShotEventKind Kind,
    int Ball,
    int? OtherBall,
    Cushion? Cushion,
    double ImpactSpeed);
