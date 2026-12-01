using System.Text.Json;
using SnookerPhysics;
using SnookerViewer;

// Creates the shot viewer: a single web page that replays shots from above.
//
//   dotnet run --project SnookerViewer
//       writes shot-viewer.html in the current folder. Double-click it to open it in a browser.
//
//   dotnet run --project SnookerViewer -- --split some-folder
//       writes the page and its data as two separate files (used for publishing online).

const double FramesPerSecond = 60.0;
const double LongestRecording = 60.0; // seconds; nothing sensible lasts longer

Table table = Table.Standard;

var shots = new List<object>();
foreach (ShotSetup shot in Shots.All())
{
    shots.Add(Record(table, shot));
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

// Runs one shot through the physics and notes where every ball is 60 times a second,
// plus at the exact moment of every collision, bounce and pot.
static object Record(Table table, ShotSetup shot)
{
    IReadOnlyList<ShotEvent> events = Simulation.Events(table, shot.Balls);
    double restTime = Math.Min(Simulation.TimeToRest(table, shot.Balls), LongestRecording);

    // Find when the last ball stops travelling (ignore balls merely spinning on the spot).
    double lastMovement = 0.0;
    int gridCount = (int)Math.Ceiling(restTime * FramesPerSecond) + 1;
    for (int k = 0; k <= gridCount; k++)
    {
        double t = k / FramesPerSecond;
        BallState[] at = Simulation.StateAt(table, shot.Balls, t);
        if (at.Any(b => b.Motion is MotionState.Sliding or MotionState.Rolling)) lastMovement = t;
    }
    double duration = Math.Min(lastMovement + 0.75, LongestRecording);

    // The moments to record: an even grid, plus every event.
    var times = new SortedSet<double>();
    for (int k = 0; k / FramesPerSecond <= duration; k++) times.Add(k / FramesPerSecond);
    foreach (ShotEvent e in events)
        if (e.Time <= duration) times.Add(e.Time);
    double[] timeList = times.ToArray();

    int count = shot.Balls.Length;
    var tracks = new List<int>[count];
    for (int i = 0; i < count; i++) tracks[i] = new List<int>();

    foreach (double t in timeList)
    {
        BallState[] at = Simulation.StateAt(table, shot.Balls, t);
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
        // Drop the tail of the recording after the ball has stopped for good.
        List<int> track = tracks[i];
        int keep = track.Count / 2;
        while (keep > 1 && track[2 * keep - 2] == track[2 * keep - 4] && track[2 * keep - 1] == track[2 * keep - 3])
            keep--;

        ShotEvent? pot = events.Cast<ShotEvent?>()
            .FirstOrDefault(e => e!.Value.Kind == ShotEventKind.BallPotted && e.Value.Ball == i);

        balls.Add(new
        {
            name = shot.BallNames[i],
            colour = shot.BallColours[i],
            track = track.Take(2 * keep).ToArray(),
            pottedAt = pot?.Time,
            pocket = pot?.Pocket?.ToString(),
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
            ShotEventKind.BallHitsBall => $"{shot.BallNames[e.Ball]} hits {shot.BallNames[e.OtherBall!.Value]}",
            ShotEventKind.BallHitsCushion => $"{shot.BallNames[e.Ball]} off the cushion",
            _ => $"{shot.BallNames[e.Ball]} potted, {Describe(e.Pocket!.Value)}",
        },
        speed = e.ImpactSpeed,
    }).ToArray();

    return new
    {
        id = shot.Id,
        name = shot.Name,
        description = shot.Description,
        duration,
        times = timeList,
        balls,
        events = eventList,
    };
}

static string Describe(Pocket pocket) => pocket switch
{
    Pocket.BottomLeft => "bottom-left pocket",
    Pocket.BottomRight => "bottom-right pocket",
    Pocket.MiddleLeft => "left middle pocket",
    Pocket.MiddleRight => "right middle pocket",
    Pocket.TopLeft => "top-left pocket",
    _ => "top-right pocket",
};
