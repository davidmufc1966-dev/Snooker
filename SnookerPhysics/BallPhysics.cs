namespace SnookerPhysics;

/// <summary>
/// The physics of ONE ball on a flat, endless cloth.
///
/// Nothing here steps forward in small time slices. Every answer comes from an exact
/// formula, so asking "where is the ball after 3 seconds?" is one direct calculation.
///
/// Axes: X and Z lie on the table, Y points up.
/// </summary>
public static class BallPhysics
{
    // ---- The numbers that describe the ball and cloth (SI units) ----

    /// <summary>Ball radius in metres.</summary>
    public const double Radius = 0.02625;

    /// <summary>Ball mass in kilograms.</summary>
    public const double Mass = 0.142;

    /// <summary>Gravity in metres per second squared.</summary>
    public const double Gravity = 9.81;

    /// <summary>How strongly the cloth grips a skidding ball.</summary>
    public const double SlidingFriction = 0.2;

    /// <summary>How strongly the cloth slows a rolling ball.</summary>
    public const double RollingResistance = 0.01;

    /// <summary>
    /// How strongly the cloth slows side spin (the ball turning like a spinning top).
    /// NOT one of the numbers in the original brief - this is a placeholder guess.
    /// </summary>
    public const double SpinFriction = 0.012;

    /// <summary>How hard the ball is to spin up: (2/5) x mass x radius squared for a solid ball.</summary>
    public const double MomentOfInertia = 0.4 * Mass * Radius * Radius;

    // Anything smaller than this is treated as zero, to absorb tiny rounding errors.
    private const double Tiny = 1e-12;

    // How quickly side spin dies away, in radians per second, every second.
    internal const double SideSpinDecay =5.0 * SpinFriction * Gravity / (2.0 * Radius);

    // ---- Striking the ball ----

    /// <summary>
    /// Hit the ball with the cue and return the ball's state the instant after.
    /// </summary>
    /// <param name="speed">Speed the ball leaves at, in metres per second.</param>
    /// <param name="tipOffsetHorizontal">
    /// Where the tip hits, left/right of centre, as a fraction of the ball's radius.
    /// Positive = right of centre (as seen by the player). 0 = centre.
    /// </param>
    /// <param name="tipOffsetVertical">
    /// Where the tip hits, above/below centre, as a fraction of the ball's radius.
    /// Positive = above centre (top spin), negative = below centre (back spin).
    /// </param>
    /// <param name="aimAngleRadians">Direction of the shot. 0 means straight along +X.</param>
    /// <param name="startPosition">Where the ball starts. Defaults to (0, 0).</param>
    public static BallState Strike(
        double speed,
        double tipOffsetHorizontal = 0.0,
        double tipOffsetVertical = 0.0,
        double aimAngleRadians = 0.0,
        Vec2 startPosition = default)
    {
        if (double.IsNaN(speed) || double.IsInfinity(speed) || speed < 0)
            throw new ArgumentOutOfRangeException(nameof(speed), "Speed must be zero or more.");

        double offsetSquared = tipOffsetHorizontal * tipOffsetHorizontal
                             + tipOffsetVertical * tipOffsetVertical;
        if (double.IsNaN(offsetSquared) || offsetSquared > 1.0)
            throw new ArgumentOutOfRangeException(
                nameof(tipOffsetHorizontal), "The tip offset must land on the ball (within 1 radius of centre).");

        double dirX = Math.Cos(aimAngleRadians);
        double dirZ = Math.Sin(aimAngleRadians);

        // The cue gives the ball a sharp push along the aim line.
        // Hitting off-centre makes that same push also twist the ball.
        // The twist works out as (5 x speed) / (2 x radius) for a hit one full radius off-centre.
        double spinPerOffset = 5.0 * speed / (2.0 * Radius);

        var velocity = new Vec2(speed * dirX, speed * dirZ);
        var spin = new Vec3(
            spinPerOffset * tipOffsetVertical * dirZ,   // top/back spin
            spinPerOffset * tipOffsetHorizontal,        // side spin
            -spinPerOffset * tipOffsetVertical * dirX); // top/back spin

        return Classify(startPosition, velocity, spin);
    }

    // ---- The main question: where is the ball at time t? ----

    /// <summary>
    /// Given the ball's state at one moment, return its state <paramref name="time"/> seconds later.
    /// </summary>
    public static BallState StateAt(BallState start, double time)
    {
        if (double.IsNaN(time) || time < 0)
            throw new ArgumentOutOfRangeException(nameof(time), "Time must be zero or more.");

        if (start.Motion == MotionState.Potted) return start; // a potted ball stays potted

        Vec2 position = start.Position;
        Vec2 velocity = start.Velocity;
        double spinX = start.AngularVelocity.X;
        double spinZ = start.AngularVelocity.Z;
        double remaining = time;

        // Side spin fades at a steady rate the whole time, independently of everything else.
        double spinY = FadeTowardsZero(start.AngularVelocity.Y, SideSpinDecay * time);

        // ---- Phase 1: sliding ----
        Vec2 slip = ContactVelocity(velocity, spinX, spinZ);
        double slipSpeed = slip.Length;
        if (slipSpeed > Tiny)
        {
            double slideTime = 2.0 * slipSpeed / (7.0 * SlidingFriction * Gravity);
            double t = Math.Min(remaining, slideTime);

            // Friction pushes opposite to the skid direction, which stays fixed while sliding.
            var slipDir = new Vec2(slip.X / slipSpeed, slip.Z / slipSpeed);
            double decel = SlidingFriction * Gravity;

            position = position + velocity * t - slipDir * (0.5 * decel * t * t);
            velocity = velocity - slipDir * (decel * t);

            if (remaining < slideTime)
            {
                double spinChange = 5.0 * decel * t / (2.0 * Radius);
                spinX += spinChange * slipDir.Z;
                spinZ -= spinChange * slipDir.X;
                return new BallState(position, velocity, new Vec3(spinX, spinY, spinZ), MotionState.Sliding);
            }

            // Sliding has finished: the ball is now gripping the cloth.
            spinX = velocity.Z / Radius;
            spinZ = -velocity.X / Radius;
            remaining -= slideTime;
        }

        // ---- Phase 2: rolling ----
        double speed = velocity.Length;
        if (speed > Tiny)
        {
            double rollDecel = RollingResistance * Gravity;
            double rollTime = speed / rollDecel;
            var dir = new Vec2(velocity.X / speed, velocity.Z / speed);

            if (remaining < rollTime)
            {
                double t = remaining;
                position = position + velocity * t - dir * (0.5 * rollDecel * t * t);
                velocity = dir * (speed - rollDecel * t);
                var spin = new Vec3(velocity.Z / Radius, spinY, -velocity.X / Radius);
                return new BallState(position, velocity, spin, MotionState.Rolling);
            }

            // Rolled all the way to a stop.
            position = position + dir * (speed * speed / (2.0 * rollDecel));
        }

        // ---- Phase 3: no longer travelling ----
        return new BallState(
            position,
            Vec2.Zero,
            new Vec3(0, spinY, 0),
            spinY != 0 ? MotionState.Spinning : MotionState.Stationary);
    }

    // ---- Handy facts about a shot ----

    /// <summary>How long (seconds) the ball skids before it starts rolling cleanly.</summary>
    public static double SlidingDuration(BallState start)
    {
        double slipSpeed = ContactVelocity(start.Velocity, start.AngularVelocity.X, start.AngularVelocity.Z).Length;
        return slipSpeed > Tiny ? 2.0 * slipSpeed / (7.0 * SlidingFriction * Gravity) : 0.0;
    }

    /// <summary>How long (seconds) until the ball is completely at rest, spin included.</summary>
    public static double TimeToRest(BallState start)
    {
        double slideTime = SlidingDuration(start);
        double rollStartSpeed = StateAt(start, slideTime).Speed;
        double travelTime = slideTime + rollStartSpeed / (RollingResistance * Gravity);
        double sideSpinTime = Math.Abs(start.AngularVelocity.Y) / SideSpinDecay;
        return Math.Max(travelTime, sideSpinTime);
    }

    /// <summary>Energy of motion in joules: travelling energy plus spinning energy.</summary>
    public static double KineticEnergy(BallState state)
    {
        Vec2 v = state.Velocity;
        Vec3 w = state.AngularVelocity;
        double travelling = 0.5 * Mass * (v.X * v.X + v.Z * v.Z);
        double spinning = 0.5 * MomentOfInertia * (w.X * w.X + w.Y * w.Y + w.Z * w.Z);
        return travelling + spinning;
    }

    /// <summary>
    /// How fast the very bottom of the ball is skidding across the cloth.
    /// Zero means the ball is rolling cleanly.
    /// </summary>
    public static Vec2 ContactVelocity(BallState state) =>
        ContactVelocity(state.Velocity, state.AngularVelocity.X, state.AngularVelocity.Z);

    // ---- Helpers ----

    private static Vec2 ContactVelocity(Vec2 velocity, double spinX, double spinZ) =>
        new(velocity.X + Radius * spinZ, velocity.Z - Radius * spinX);

    internal static double FadeTowardsZero(double value, double amount) =>
        Math.Sign(value) * Math.Max(0.0, Math.Abs(value) - amount);

    /// <summary>
    /// Describes the stretch of motion the ball is in right now (sliding or rolling):
    /// its steady acceleration and how long that stretch lasts if nothing interrupts it.
    /// Returns false if the ball is not travelling. Must agree exactly with StateAt.
    /// </summary>
    internal static bool TryGetTravelPhase(BallState state, out Vec2 acceleration, out double duration)
    {
        Vec2 slip = ContactVelocity(state);
        double slipSpeed = slip.Length;
        if (slipSpeed > Tiny)
        {
            double decel = SlidingFriction * Gravity;
            acceleration = new Vec2(-decel * slip.X / slipSpeed, -decel * slip.Z / slipSpeed);
            duration = 2.0 * slipSpeed / (7.0 * decel);
            return true;
        }

        double speed = state.Velocity.Length;
        if (speed > Tiny)
        {
            double rollDecel = RollingResistance * Gravity;
            acceleration = new Vec2(-rollDecel * state.Velocity.X / speed, -rollDecel * state.Velocity.Z / speed);
            duration = speed / rollDecel;
            return true;
        }

        acceleration = Vec2.Zero;
        duration = 0.0;
        return false;
    }

    internal static BallState Classify(Vec2 position, Vec2 velocity, Vec3 spin)
    {
        MotionState motion;
        if (ContactVelocity(velocity, spin.X, spin.Z).Length > Tiny) motion = MotionState.Sliding;
        else if (velocity.Length > Tiny) motion = MotionState.Rolling;
        else if (spin.Y != 0) motion = MotionState.Spinning;
        else motion = MotionState.Stationary;
        return new BallState(position, velocity, spin, motion);
    }
}
