using SnookerPhysics;

namespace SnookerViewer;

/// <summary>One shot to show in the viewer: the balls as they are the instant after the cue strikes.</summary>
public sealed record ShotSetup(
    string Id,
    string Name,
    string Description,
    BallState[] Balls,
    string[] BallNames,
    string[] BallColours);

/// <summary>
/// The list of shots that appear in the viewer.
///
/// TO TRY YOUR OWN SHOT: scroll to "MyShot" at the bottom of this file, change the
/// numbers, then run:   dotnet run --project SnookerViewer
/// and open the shot-viewer.html file it creates.
/// </summary>
public static class Shots
{
    private static readonly Table Table = Table.Standard;

    public static IReadOnlyList<ShotSetup> All() => new[]
    {
        PotTheBlack("pot-black", "Pot the black",
            "Straight pot into the top-right corner with a little back spin. The cue ball stops short.",
            speed: 2.0, tipHeight: -0.3),
        PotTheBlack("in-off", "Follow the black in",
            "The same pot played harder with heavy top spin. The cue ball follows the black into the pocket.",
            speed: 3.0, tipHeight: 0.6),
        BreakOff("break", "Break-off",
            "The opening shot at 5 m/s from the D into the end of the back row of reds.",
            speed: 5.0),
        BreakOff("hard-break", "Hard break-off",
            "The same shot at 8 m/s. Much harder than a real player would choose.",
            speed: 8.0),
        ThreeHeights(),
        CutIntoMiddle(),
        RoundTheAngles(),
        MyShot(),
    };

    // ---- Ready-made shots ----

    private static ShotSetup PotTheBlack(string id, string name, string description, double speed, double tipHeight)
    {
        BallState[] balls = Rack.Standard(Table);
        Vec2 black = balls[Rack.Black].Position;
        Vec2 pocket = Table.PocketCentre(Pocket.TopRight);
        double angle = Math.Atan2(pocket.Z - black.Z, pocket.X - black.X);
        var cue = new Vec2(black.X - 0.5 * Math.Cos(angle), black.Z - 0.5 * Math.Sin(angle));
        balls[Rack.CueBall] = BallPhysics.Strike(speed, 0.0, tipHeight, angle, cue);
        return FullTable(id, name, description, balls);
    }

    private static ShotSetup BreakOff(string id, string name, string description, double speed)
    {
        BallState[] balls = Rack.Standard(Table);
        Vec2 from = balls[Rack.CueBall].Position;
        Vec2 target = balls[Rack.BallCount - 1].Position; // the last red in the back row
        double angle = Math.Atan2(target.Z - from.Z, target.X - from.X);
        balls[Rack.CueBall] = BallPhysics.Strike(speed, 0.0, 0.0, angle, from);
        return FullTable(id, name, description, balls);
    }

    // Three identical straight shots side by side. Only the height of the tip on the cue ball differs.
    private static ShotSetup ThreeHeights()
    {
        var balls = new List<BallState>();
        var names = new List<string>();
        var colours = new List<string>();

        (string label, double height, double z)[] lanes =
        {
            ("top spin", 0.5, -0.45),
            ("centre", 0.0, 0.0),
            ("back spin", -0.5, 0.45),
        };

        foreach ((string label, double height, double z) in lanes)
        {
            balls.Add(BallPhysics.Strike(2.5, 0.0, height, 0.0, new Vec2(-0.6, z)));
            names.Add($"Cue ball ({label})");
            colours.Add("white");

            balls.Add(BallState.AtRest(new Vec2(0.0, z)));
            names.Add($"Red ({label} lane)");
            colours.Add("red");
        }

        return new ShotSetup("three-heights", "Top, centre and back spin",
            "Three identical straight shots at 2.5 m/s. Only the tip height changes: follow, near-stun and screw back.",
            balls.ToArray(), names.ToArray(), colours.ToArray());
    }

    // An angled pot, aimed with the "ghost ball" method: aim the cue ball at the spot where
    // it must be at impact for the line of centres to point at the pocket.
    private static ShotSetup CutIntoMiddle()
    {
        var red = new Vec2(-0.10, 0.55);
        var cue = new Vec2(-0.90, 0.10);
        Vec2 pocket = Table.PocketCentre(Pocket.MiddleRight);

        Vec2 toPocket = pocket - red;
        double length = toPocket.Length;
        var ghost = new Vec2(
            red.X - toPocket.X / length * 2.0 * BallPhysics.Radius,
            red.Z - toPocket.Z / length * 2.0 * BallPhysics.Radius);
        double angle = Math.Atan2(ghost.Z - cue.Z, ghost.X - cue.X);

        return new ShotSetup("cut", "Cut into the middle",
            "An angled pot on a red into the middle pocket, aimed at the 'ghost ball' position.",
            new[] { BallPhysics.Strike(2.0, 0.0, 0.0, angle, cue), BallState.AtRest(red) },
            new[] { "Cue ball", "Red" },
            new[] { "white", "red" });
    }

    private static ShotSetup RoundTheAngles() =>
        new("angles", "Round the angles",
            "One ball on its own at 4 m/s, about 29 degrees off straight, running round the cushions.",
            new[] { BallPhysics.Strike(4.0, 0.0, 0.0, 0.5) },
            new[] { "Cue ball" },
            new[] { "white" });

    // ---- YOUR SHOT: change these numbers to try anything you like ----
    private static ShotSetup MyShot()
    {
        // Where the cue ball starts, in metres from the middle of the table.
        // X runs along the table (-1.78 is the baulk end, +1.78 the black end).
        // Z runs across it (-0.86 to +0.86; positive is the right-hand side from the baulk end).
        double cueX = -1.05;
        double cueZ = -0.15;

        double aimDegrees = 4.0;   // 0 = straight up the table, 90 = straight across to the right
        double speed = 3.5;        // metres per second (1 = gentle, 3 = firm, 6 = very hard)
        double tipSide = 0.0;      // -1 (far left) to +1 (far right); 0 = centre
        double tipHeight = 0.0;    // -1 (bottom) to +1 (top); 0 = centre

        BallState[] balls = Rack.Standard(Table);
        balls[Rack.CueBall] = BallPhysics.Strike(
            speed, tipSide, tipHeight, aimDegrees * Math.PI / 180.0, new Vec2(cueX, cueZ));

        return FullTable("my-shot", "My shot",
            "A shot you can change yourself: edit the numbers at the bottom of SnookerViewer/Shots.cs.",
            balls);
    }

    // ---- Helpers ----

    private static ShotSetup FullTable(string id, string name, string description, BallState[] balls)
    {
        var names = new string[balls.Length];
        var colours = new string[balls.Length];
        for (int i = 0; i < balls.Length; i++)
        {
            names[i] = Rack.Name(i);
            colours[i] = i switch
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
        }
        return new ShotSetup(id, name, description, balls, names, colours);
    }
}
