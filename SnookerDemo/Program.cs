using SnookerPhysics;

// Hit the ball dead centre at 2 metres per second, then print where it is every 0.05 seconds.
BallState start = BallPhysics.Strike(speed: 2.0);

double slideTime = BallPhysics.SlidingDuration(start);
double restTime = BallPhysics.TimeToRest(start);

Console.WriteLine("Centre-ball strike at 2.00 m/s");
Console.WriteLine($"Slides for {slideTime:F3} s, comes to rest after {restTime:F3} s");
Console.WriteLine();
Console.WriteLine("time (s)   position (m)   speed (m/s)   state");
Console.WriteLine("--------   ------------   -----------   ----------");

const double step = 0.05;
for (int i = 0; ; i++)
{
    double t = i * step;
    BallState ball = BallPhysics.StateAt(start, t);
    Console.WriteLine($"{t,8:F2}   {ball.Position.X,12:F4}   {ball.Speed,11:F4}   {ball.Motion}");
    if (ball.Motion == MotionState.Stationary) break;
}
