using SnookerPhysics;

// Run with no extra words to see a break-off shot with all 22 balls.
// Add a word on the end to see the earlier demos:
//     dotnet run --project SnookerDemo -- cushions    (step 2: one ball bouncing round the table)
//     dotnet run --project SnookerDemo -- straight    (step 1: one ball on an endless cloth)
string mode = args.Length > 0 ? args[0] : "break";
if (mode == "straight")
    ShowStraightShot();
else if (mode == "cushions")
    ShowCushionShot();
else
    ShowBreakOff();

// The opening shot of a frame: cue ball from the D into the end of the back row of reds.
static void ShowBreakOff()
{
    Table table = Table.Standard;
    BallState[] start = Rack.Standard(table);

    Vec2 from = start[Rack.CueBall].Position;
    Vec2 target = start[Rack.BallCount - 1].Position; // the last red in the back row
    double angle = Math.Atan2(target.Z - from.Z, target.X - from.X);
    start[Rack.CueBall] = BallPhysics.Strike(speed: 5.0, aimAngleRadians: angle, startPosition: from);

    IReadOnlyList<ShotEvent> events = Simulation.Events(table, start);
    double restTime = Simulation.TimeToRest(table, start);

    Console.WriteLine("Break-off: centre-ball strike at 5.00 m/s from the D into the back row of reds.");
    Console.WriteLine($"All balls at rest after {restTime:F2} s. {events.Count} things happened:");
    Console.WriteLine($"  {events.Count(e => e.Kind == ShotEventKind.BallHitsBall)} ball-to-ball collisions");
    Console.WriteLine($"  {events.Count(e => e.Kind == ShotEventKind.BallHitsCushion)} cushion bounces");
    Console.WriteLine();

    Console.WriteLine("The first 15 events:");
    Console.WriteLine("time (s)   what happened                          closing speed (m/s)");
    foreach (ShotEvent e in events.Take(15))
    {
        string what = e.Kind == ShotEventKind.BallHitsBall
            ? $"{Rack.Name(e.Ball)} hits {Rack.Name(e.OtherBall!.Value)}"
            : $"{Rack.Name(e.Ball)} hits cushion {e.Cushion}";
        Console.WriteLine($"{e.Time,8:F4}   {what,-38} {e.ImpactSpeed,8:F3}");
    }

    BallState[] end = Simulation.StateAt(table, start, restTime + 1e-6);
    Console.WriteLine();
    Console.WriteLine("Where every ball started and finished (metres from the middle of the table):");
    Console.WriteLine("ball         start x   start z     end x     end z    moved (m)");
    for (int i = 0; i < end.Length; i++)
    {
        Vec2 a = start[i].Position, b = end[i].Position;
        Console.WriteLine($"{Rack.Name(i),-10}   {a.X,7:F3}   {a.Z,7:F3}   {b.X,7:F3}   {b.Z,7:F3}   {(b - a).Length,8:F3}");
    }
}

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
