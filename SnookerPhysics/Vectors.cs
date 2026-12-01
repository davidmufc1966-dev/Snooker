namespace SnookerPhysics;

/// <summary>
/// A pair of numbers on the table surface. X runs along the table, Z runs across it.
/// Used for the ball's position (metres) and velocity (metres per second).
/// </summary>
public readonly record struct Vec2(double X, double Z)
{
    public static readonly Vec2 Zero = new(0, 0);

    public double Length => Math.Sqrt(X * X + Z * Z);

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Z + b.Z);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Z - b.Z);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Z * s);
    public static Vec2 operator *(double s, Vec2 a) => new(a.X * s, a.Z * s);
}

/// <summary>
/// Three numbers: X and Z lie on the table, Y points straight up.
/// Used for spin (angular velocity, radians per second). Each number says how fast
/// the ball is turning around that axis. Y is side spin; X and Z are top/back spin.
/// </summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static readonly Vec3 Zero = new(0, 0, 0);
}
