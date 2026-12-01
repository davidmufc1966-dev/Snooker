using SnookerPhysics;

// Run with no extra words to see a shot bouncing round the table.
// Run with the word "straight" to see the original step-1 shot on an endless cloth:
//     dotnet run --project SnookerDemo -- straight
if (args.Length > 0 && args[0] == "straight")
    ShowStraightShot();
else
    ShowCushionShot();

// A firm shot from the middle of the table, aimed at an angle so it visits several cushions.
static void ShowCushionShot()
{
    Table table = Table.Standard;
    BallState start = BallPhysics.Strike(speed: 4.0, aimAngleRadians: 0.5);

    IReadOnlyList<CushionHit> hits = TablePhysics.CushionHits(table, start);
    double restTime = TablePhysics.TimeToRest(table, start);

    Console.WriteLine($"Table: {table.Length} m long, {table.Width} m wide. Middle of the table is (0, 0).");
    Console.WriteLine("Centre-ball strike at 4.00 m/s from the middle, aimed about 29 degrees off straight.");
    Console.WriteLine($"Comes to rest after {restTime:F2} s, having hit {hits.Count} cushions.");
    Console.WriteLine();
    Console.WriteLine("Cushion hits:");
    Console.WriteLine("time (s)   cushion    x (m)     z (m)    speed into cushion (m/s)");
    foreach (CushionHit hit in hits)
        Console.WriteLine($"{hit.Time,8:F3}   {hit.Cushion,-7}  {hit.Position.X,7:F3}   {hit.Position.Z,7:F3}   {hit.ImpactSpeed,8:F3}");

    Console.WriteLine();
    Console.WriteLine("Position every 0.25 s:");
    Console.WriteLine("time (s)     x (m)     z (m)   speed (m/s)   state");
    Console.WriteLine("--------   -------   -------   -----------   ----------");

    const double step = 0.25;
    for (int i = 0; ; i++)
    {
        double t = i * step;
        BallState ball = TablePhysics.StateAt(table, start, t);
        Console.WriteLine($"{t,8:F2}   {ball.Position.X,7:F3}   {ball.Position.Z,7:F3}   {ball.Speed,11:F4}   {ball.Motion}");
        if (ball.Motion == MotionState.Stationary) break;
    }
}

// Step 1: hit the ball dead centre at 2 m/s on an endless cloth, printing every 0.05 seconds.
static void ShowStraightShot()
{
    BallState start = BallPhysics.Strike(speed: 2.0);

    double slideTime = BallPhysics.SlidingDuration(start);
    double restTime = BallPhysics.TimeToRest(start);

    Console.WriteLine("Centre-ball strike at 2.00 m/s (no cushions)");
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
}
