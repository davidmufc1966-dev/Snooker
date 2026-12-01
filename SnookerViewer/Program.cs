using System.Text.Json;
using SnookerPhysics;
using SnookerRules;
using SnookerViewer;

// Creates the shot viewer: a single web page that replays shots from above.
//
//   dotnet run --project SnookerViewer
//       writes shot-viewer.html in the current folder. Double-click it to open it in a browser.
//
//   dotnet run --project SnookerViewer -- --split some-folder
//       writes the page and its data as two separate files (used for publishing online).
//
//   dotnet run --project SnookerViewer -- --seeds 5 9
//       plays a different frame. Any two whole numbers; the same pair always gives the same frame.

const double LongestRecording = 60.0; // seconds; nothing sensible lasts longer
const int MostShotsInAFrame = 250;    // a safety limit so a silly frame cannot go on for ever

Table table = Table.Standard;

// ---- A whole frame between two computer players ----
var frameShots = new List<object>();
Frame frame = Frame.Start(table);
uint seedA = 100, seedB = 200;
int seedArg = Array.IndexOf(args, "--seeds");
if (seedArg >= 0 && seedArg + 2 < args.Length)
{
    seedA = uint.Parse(args[seedArg + 1]);
    seedB = uint.Parse(args[seedArg + 2]);
}
var players = new[]
{
    new AutoPlayer(seedA, aimErrorDegrees: 0.45),
    new AutoPlayer(seedB, aimErrorDegrees: 0.45),
};
int fouls = 0, highestBreak = 0;
string[] rackNames = Enumerable.Range(0, Rack.BallCount).Select(Rack.Name).ToArray();
string[] rackColours = Enumerable.Range(0, Rack.BallCount).Select(RackColour).ToArray();

while (!frame.IsOver && frameShots.Count < MostShotsInAFrame)
{
    int player = frame.CurrentPlayer;
    int[] scoreBefore = frame.Scores.ToArray();
    string ballOn = frame.BallOn.ToString();
    bool inHand = frame.CueBallInHand;

    PlannedShot plan = players[player].Choose(frame);
    ShotResult result = frame.PlayShot(plan.Speed, plan.Angle, 0.0, plan.TipHeight, plan.NominatedColour);

    if (result.Ruling.IsFoul) fouls++;
    highestBreak = Math.Max(highestBreak, frame.CurrentBreak);

    string label = result.Ruling.IsFoul
        ? $"Foul, {result.Ruling.Penalty} away"
        : result.Ruling.Points > 0
            ? $"{string.Join(" and ", result.Ruling.Potted.Select(Rack.Name))}, {result.Ruling.Points}"
            : "No pot";

    frameShots.Add(new
    {
        recording = Record(table, result.StartBalls.ToArray(), rackNames, rackColours, framesPerSecond: 30.0),
        player,
        ballOn,
        inHand,
        intention = $"Player {player + 1} {plan.Intention}.",
        call = result.Description,
        label,
        foul = result.Ruling.IsFoul,
        points = result.Ruling.Points,
        scoreBefore,
        scoreAfter = frame.Scores.ToArray(),
        breakAfter = result.Ruling.IsFoul || result.Ruling.Points == 0 ? 0 : frame.CurrentBreak,
    });
}
Console.WriteLine($"Recorded a frame of {frameShots.Count} shots. " +
    (frame.IsOver ? $"Player {frame.Winner + 1} won {frame.Scores[0]}-{frame.Scores[1]}." : "It was stopped unfinished.") +
    $" Fouls: {fouls}. Highest break: {highestBreak}.");

// ---- The single practice shots ----
var shots = new List<object>();
foreach (ShotSetup shot in Shots.All())
{
    var recording = Record(table, shot.Balls, shot.BallNames, shot.BallColours, framesPerSecond: 60.0);
    shots.Add(new { id = shot.Id, name = shot.Name, description = shot.Description, recording });
    Console.WriteLine($"Recorded: {shot.Name}");
}

var data = new
{
    table = new
    {
        length = table.Length,
        width = table.Width,
        cornerReach = table.CornerPocketReach,
        middleReach = table.MiddlePocketReach,
        ballRadius = BallPhysics.Radius,
        baulkLine = -table.Length / 2.0 + Rack.BaulkLineDistance,
        dRadius = Rack.DRadius,
        spots = Rack.Standard(table).Skip(Rack.Yellow).Take(6)
            .Select(b => new[] { b.Position.X, b.Position.Z }).ToArray(),
        pockets = Table.AllPockets.Select(p => new
        {
            name = p.ToString(),
            x = table.PocketCentre(p).X,
            z = table.PocketCentre(p).Z,
            middle = p is Pocket.MiddleLeft or Pocket.MiddleRight,
        }).ToArray(),
    },
    frame = new
    {
        shots = frameShots,
        finished = frame.IsOver,
        winner = frame.Winner,
        finalScore = frame.Scores.ToArray(),
    },
    shots,
};

string json = JsonSerializer.Serialize(data);
string template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "template.html"));
const string Marker = "<!--SHOT_DATA-->";
if (!template.Contains(Marker)) throw new InvalidOperationException("template.html has lost its data marker.");

int split = Array.IndexOf(args, "--split");
if (split >= 0 && split + 1 < args.Length)
{
    // Two files: the page (which loads shots.json itself) and the data.
    string folder = args[split + 1];
    Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder, "page.html"), template.Replace(Marker, ""));
    File.WriteAllText(Path.Combine(folder, "shots.json"), json);
    Console.WriteLine($"Wrote page.html and shots.json to {Path.GetFullPath(folder)}");
}
else
{
    // One self-contained file with the data built in.
    string embedded = "<script id=\"shot-data\" type=\"application/json\">" + json.Replace("</", "<\\/") + "</script>";
    string page = "<!doctype html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n"
                + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n</head>\n<body>\n"
                + template.Replace(Marker, embedded)
                + "\n</body>\n</html>\n";
    string path = Path.GetFullPath("shot-viewer.html");
    File.WriteAllText(path, page);
    Console.WriteLine($"Wrote {path}");
    Console.WriteLine("Open that file in a web browser to watch the shots.");
}

static string RackColour(int ball) => ball switch
{
    Rack.CueBall => "white",
    Rack.Yellow => "yellow",
    Rack.Green => "green",
    Rack.Brown => "brown",
    Rack.Blue => "blue",
    Rack.Pink => "pink",
    Rack.Black => "black",
    _ => "red",
};

// Runs one shot through the physics and notes where every ball is many times a second,
// plus at the exact moment of every collision, bounce and pot. Balls that were already
// off the table when the shot began are left out.
static object Record(Table table, BallState[] start, string[] names, string[] colours, double framesPerSecond)
{
    IReadOnlyList<ShotEvent> events = Simulation.Events(table, start);
    double restTime = Math.Min(Simulation.TimeToRest(table, start), LongestRecording);

    // Find when the last ball stops travelling (ignore balls merely spinning on the spot).
    double lastMovement = 0.0;
    int gridCount = (int)Math.Ceiling(restTime * 20.0) + 1;
    for (int k = 0; k <= gridCount; k++)
    {
        double t = k / 20.0;
        BallState[] at = Simulation.StateAt(table, start, t);
        if (at.Any(b => b.Motion is MotionState.Sliding or MotionState.Rolling)) lastMovement = t;
    }
    double duration = Math.Min(lastMovement + 0.75, LongestRecording);

    // The moments to record: an even grid, plus every event.
    var times = new SortedSet<double>();
    for (int k = 0; k / framesPerSecond <= duration; k++) times.Add(k / framesPerSecond);
    foreach (ShotEvent e in events)
        if (e.Time <= duration) times.Add(e.Time);
    double[] timeList = times.ToArray();

    int count = start.Length;
    var tracks = new List<int>[count];
    for (int i = 0; i < count; i++) tracks[i] = new List<int>();

    foreach (double t in timeList)
    {
        BallState[] at = Simulation.StateAt(table, start, t);
        for (int i = 0; i < count; i++)
        {
            // Whole numbers of tenths of a millimetre keep the file small.
            tracks[i].Add((int)Math.Round(at[i].Position.X * 10000.0));
            tracks[i].Add((int)Math.Round(at[i].Position.Z * 10000.0));
        }
    }

    var balls = new List<object>();
    for (int i = 0; i < count; i++)
    {
        if (start[i].Motion == MotionState.Potted) continue; // not on the table for this shot

        // Drop the tail of the recording after the ball has stopped for good.
        List<int> track = tracks[i];
        int keep = track.Count / 2;
        while (keep > 1 && track[2 * keep - 2] == track[2 * keep - 4] && track[2 * keep - 1] == track[2 * keep - 3])
            keep--;

        ShotEvent? pot = events.Cast<ShotEvent?>()
            .FirstOrDefault(e => e!.Value.Kind == ShotEventKind.BallPotted && e.Value.Ball == i);

        balls.Add(new
        {
            name = names[i],
            colour = colours[i],
            track = track.Take(2 * keep).ToArray(),
            pottedAt = pot?.Time,
        });
    }

    var eventList = events.Where(e => e.Time <= duration).Select(e => new
    {
        t = e.Time,
        kind = e.Kind switch
        {
            ShotEventKind.BallHitsBall => "ball",
            ShotEventKind.BallHitsCushion => "cushion",
            _ => "pot",
        },
        text = e.Kind switch
        {
            ShotEventKind.BallHitsBall => $"{names[e.Ball]} hits {names[e.OtherBall!.Value]}",
            ShotEventKind.BallHitsCushion => $"{names[e.Ball]} off the cushion",
            _ => $"{names[e.Ball]} potted, {AutoPlayer.Describe(e.Pocket!.Value)}",
        },
        speed = e.ImpactSpeed,
    }).ToArray();

    return new { duration, times = timeList, balls, events = eventList };
}
