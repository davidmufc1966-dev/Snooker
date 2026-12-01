using SnookerPhysics;
using SnookerRules;

// Run with no extra words to see a few shots of a frame played under the rules.
// Add a word on the end to see the other demos:
//     dotnet run --project SnookerDemo -- pot         (step 4: the black potted into a corner pocket)
//     dotnet run --project SnookerDemo -- follow      (same pot with top spin: the cue ball goes in too)
//     dotnet run --project SnookerDemo -- break       (step 3: a break-off with all 22 balls)
//     dotnet run --project SnookerDemo -- cushions    (step 2: one ball bouncing round the table)
//     dotnet run --project SnookerDemo -- straight    (step 1: one ball on an endless cloth)
string mode = args.Length > 0 ? args[0] : "frame";
if (mode == "frame")
    ShowFrame();
else if (mode == "straight")
    ShowStraightShot();
else if (mode == "cushions")
    ShowCushionShot();
else if (mode == "break")
    ShowBreakOff();
else if (mode == "follow")
    ShowPot(speed: 3.0, tipHeight: 0.6, "Straight pot on the black with heavy top spin, 3.00 m/s.");
else
    ShowPot(speed: 2.0, tipHeight: -0.3, "Straight pot on the black with a little back spin, 2.00 m/s.");

// The closing stages of a frame: two reds and the six colours are left, with player 1 at the table.
static void ShowFrame()
{
    Table table = Table.Standard;
    BallState[] spots = Rack.Standard(table);

    // Start from a full rack, then take 13 reds off and move the last two near the top pockets.
    var balls = (BallState[])spots.Clone();
    var potted = new BallState(new Vec2(0, 0), Vec2.Zero, Vec3.Zero, MotionState.Potted);
    for (int i = Rack.FirstRed; i < Rack.BallCount; i++) balls[i] = potted;
    int redA = Rack.FirstRed, redB = Rack.FirstRed + 1;
    balls[redA] = BallState.AtRest(new Vec2(1.5, 0.6));
    balls[redB] = BallState.AtRest(new Vec2(1.5, -0.6));
    balls[Rack.CueBall] = BallState.AtRest(new Vec2(1.15, 0.25));

    Frame frame = Frame.Custom(table, balls, scorePlayer0: 31, scorePlayer1: 40);

    Console.WriteLine("The end of a frame. Two reds and all six colours are left.");
    PrintState(frame);

    // Each line: a short note, then the shot itself.
    Play(frame, "pot the red into the top-right pocket",
        f => f.PlayShot(2.0, AimAt(f, redA, Pocket.TopRight), 0.0, -0.3));
    Play(frame, "pot the black into the top-left pocket",
        f => f.PlayShot(2.0, AimAt(f, Rack.Black, Pocket.TopLeft), 0.0, -0.3, Rack.Black));
    Play(frame, "pot the last red into the top-left pocket",
        f => f.PlayShot(2.0, AimAt(f, redB, Pocket.TopLeft), 0.0, -0.3));
    Play(frame, "play the black again, but far too gently to reach it",
        f => f.PlayShot(0.15, AimAt(f, Rack.Black, Pocket.TopRight), 0.0, 0.0, Rack.Black));
    Play(frame, "roll the cue ball up to the yellow without potting it",
        f => f.PlayShot(1.2, DirectionTo(f, Rack.Yellow)));
    Play(frame, "play hard towards the yellow with top spin",
        f => f.PlayShot(6.0, DirectionTo(f, Rack.Yellow), 0.0, 0.5));
}

static void Play(Frame frame, string intention, Func<Frame, ShotResult> shot)
{
    if (frame.IsOver) return;
    Console.WriteLine();
    Console.WriteLine($"Player {frame.CurrentPlayer + 1} tries to {intention}.");
    ShotResult result = shot(frame);
    Console.WriteLine("  " + result.Description);
    PrintState(frame);
}

static void PrintState(Frame frame)
{
    string next = frame.IsOver
        ? "frame over"
        : $"Player {frame.CurrentPlayer + 1} to play, on {frame.BallOn}" + (frame.CueBallInHand ? ", cue ball in hand" : "");
    Console.WriteLine($"  Score: Player 1 {frame.Scores[0]} - {frame.Scores[1]} Player 2.  Reds left: {frame.RedsRemaining}.  Next: {next}.");
}

// Straight from the cue ball to the middle of the given ball.
static double DirectionTo(Frame frame, int ball)
{
    Vec2 cue = frame.Balls[Rack.CueBall].Position, target = frame.Balls[ball].Position;
    return Math.Atan2(target.Z - cue.Z, target.X - cue.X);
}

// "Ghost ball" aiming: aim at the spot the cue ball must reach for the object ball to head for the pocket.
static double AimAt(Frame frame, int ball, Pocket pocket)
{
    Vec2 cue = frame.Balls[Rack.CueBall].Position, target = frame.Balls[ball].Position;
    Vec2 hole = frame.Table.PocketCentre(pocket);
    double toPocket = Math.Atan2(hole.Z - target.Z, hole.X - target.X);
    double ghostX = target.X - 2.0 * BallPhysics.Radius * Math.Cos(toPocket);
    double ghostZ = target.Z - 2.0 * BallPhysics.Radius * Math.Sin(toPocket);
    return Math.Atan2(ghostZ - cue.Z, ghostX - cue.X);
}

// The cue ball is placed half a metre behind the black, in line with the top-right pocket.
static void ShowPot(double speed, double tipHeight, string title)
{
    Table table = Table.Standard;
    BallState[] start = Rack.Standard(table);

    Vec2 black = start[Rack.Black].Position;
    Vec2 pocket = table.PocketCentre(Pocket.TopRight);
    double angle = Math.Atan2(pocket.Z - black.Z, pocket.X - black.X);
    var cue = new Vec2(black.X - 0.5 * Math.Cos(angle), black.Z - 0.5 * Math.Sin(angle));
    start[Rack.CueBall] = BallPhysics.Strike(speed, 0.0, tipHeight, angle, cue);

    Console.WriteLine(title);
    PrintShot(table, start);
}

// Prints everything that happens in a shot, then where each ball that moved ended up.
static void PrintShot(Table table, BallState[] start)
{
    IReadOnlyList<ShotEvent> events = Simulation.Events(table, start);
    double restTime = Simulation.TimeToRest(table, start);
    BallState[] end = Simulation.StateAt(table, start, restTime + 1e-6);

    Console.WriteLine($"All balls at rest after {restTime:F2} s.");
    Console.WriteLine();
    Console.WriteLine("time (s)   what happened                              speed (m/s)");
    foreach (ShotEvent e in events.Take(20))
    {
        string what = e.Kind switch
        {
            ShotEventKind.BallHitsBall => $"{Rack.Name(e.Ball)} hits {Rack.Name(e.OtherBall!.Value)}",
            ShotEventKind.BallHitsCushion => $"{Rack.Name(e.Ball)} hits cushion {e.Cushion}",
            _ => $"{Rack.Name(e.Ball)} POTTED in {e.Pocket} pocket",
        };
        Console.WriteLine($"{e.Time,8:F4}   {what,-42} {e.ImpactSpeed,8:F3}");
    }
    if (events.Count > 20) Console.WriteLine($"   ... and {events.Count - 20} more");

    Console.WriteLine();
    Console.WriteLine("Balls that moved (metres from the middle of the table):");
    Console.WriteLine("ball         start x   start z     end x     end z   result");
    for (int i = 0; i < end.Length; i++)
    {
        Vec2 a = start[i].Position, b = end[i].Position;
        if ((b - a).Length < 0.0005) continue;
        string result = end[i].Motion == MotionState.Potted ? "potted" : $"moved {(b - a).Length:F3} m";
        Console.WriteLine($"{Rack.Name(i),-10}   {a.X,7:F3}   {a.Z,7:F3}   {b.X,7:F3}   {b.Z,7:F3}   {result}");
    }

    int potted = end.Count(b => b.Motion == MotionState.Potted);
    Console.WriteLine();
    Console.WriteLine($"{potted} ball(s) potted, {end.Length - potted} left on the table.");
}

// The opening shot of a frame: cue ball from the D into the end of the back row of reds.
static void ShowBreakOff()
{
    Table table = Table.Standard;
    BallState[] start = Rack.Standard(table);

    Vec2 from = start[Rack.CueBall].Position;
    Vec2 target = start[Rack.BallCount - 1].Position; // the last red in the back row
    double angle = Math.Atan2(target.Z - from.Z, target.X - from.X);
    start[Rack.CueBall] = BallPhysics.Strike(speed: 5.0, aimAngleRadians: angle, startPosition: from);

    Console.WriteLine("Break-off: centre-ball strike at 5.00 m/s from the D into the back row of reds.");
    PrintShot(table, start);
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
