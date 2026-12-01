using SnookerPhysics;

namespace SnookerRules;

/// <summary>Everything about one shot that has just been played.</summary>
/// <param name="Player">Who played it (0 or 1).</param>
/// <param name="BallOn">What they were required to hit.</param>
/// <param name="Ruling">The referee's decision.</param>
/// <param name="StartBalls">Every ball the instant after the cue struck.</param>
/// <param name="Events">Every collision, bounce and pot, in order.</param>
/// <param name="Duration">Seconds until every ball had stopped.</param>
/// <param name="Description">A sentence or two saying what happened, for showing to the player.</param>
/// <param name="Playback">The recorded shot. Ask it where the balls are at any moment to animate the shot.</param>
public sealed record ShotResult(
    int Player,
    BallOn BallOn,
    Ruling Ruling,
    IReadOnlyList<BallState> StartBalls,
    IReadOnlyList<ShotEvent> Events,
    double Duration,
    string Description,
    ShotPlayback Playback);

/// <summary>
/// One frame of snooker between two players (numbered 0 and 1).
/// It remembers where every ball is, the scores, whose turn it is and which ball is on.
/// Call <see cref="PlayShot"/> for each shot; it runs the physics, applies the rules and
/// updates everything.
///
/// Not included yet: free balls, the "miss" rule, touching balls, and the option to make
/// the opponent play again after a foul.
/// </summary>
public sealed class Frame
{
    private const double Diameter = 2.0 * BallPhysics.Radius;

    private readonly BallState[] _balls;
    private readonly int[] _scores = new int[2];
    private readonly Vec2[] _spots;

    private Frame(Table table, BallState[] balls)
    {
        Table = table;
        _balls = balls;
        _spots = Rack.Standard(table).Select(b => b.Position).ToArray();
    }

    // ---- What you can read ----

    public Table Table { get; }

    /// <summary>All 22 balls, in the order used by <see cref="Rack"/> (0 is the cue ball).</summary>
    public IReadOnlyList<BallState> Balls => _balls;

    /// <summary>The two players' scores.</summary>
    public IReadOnlyList<int> Scores => _scores;

    /// <summary>Whose turn it is: 0 or 1.</summary>
    public int CurrentPlayer { get; private set; }

    /// <summary>Points scored so far in the current visit to the table.</summary>
    public int CurrentBreak { get; private set; }

    /// <summary>What the current player must hit first.</summary>
    public BallOn BallOn { get; private set; }

    /// <summary>
    /// True at the start of the frame and after the cue ball has been potted: the player
    /// may move the cue ball anywhere in the D with <see cref="PlaceCueBall"/> before playing.
    /// </summary>
    public bool CueBallInHand { get; private set; }

    public bool IsOver { get; private set; }

    /// <summary>The winner (0 or 1) once the frame is over; null before then.</summary>
    public int? Winner { get; private set; }

    /// <summary>How many reds are still on the table.</summary>
    public int RedsRemaining => _balls.Skip(Rack.FirstRed).Count(b => b.Motion != MotionState.Potted);

    // ---- Starting a frame ----

    /// <summary>A new frame: all 22 balls in place, player 0 to break, cue ball in the D.</summary>
    public static Frame Start(Table? table = null)
    {
        Table t = table ?? Table.Standard;
        var frame = new Frame(t, Rack.Standard(t)) { CueBallInHand = true };
        frame.BallOn = frame.NextBallOn(justPottedRed: false);
        return frame;
    }

    /// <summary>
    /// A frame picked up part-way through, for practice set-ups and tests. Give all 22
    /// balls in <see cref="Rack"/> order; mark the ones no longer on the table as Potted.
    /// </summary>
    /// <param name="colourOfChoice">True if the player has just potted a red and is now on a colour.</param>
    public static Frame Custom(
        Table table,
        IReadOnlyList<BallState> balls,
        int currentPlayer = 0,
        int scorePlayer0 = 0,
        int scorePlayer1 = 0,
        bool colourOfChoice = false,
        bool cueBallInHand = false)
    {
        if (balls.Count != Rack.BallCount)
            throw new ArgumentException($"Exactly {Rack.BallCount} balls are needed, in Rack order.", nameof(balls));
        if (currentPlayer is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(currentPlayer), "Players are numbered 0 and 1.");

        var frame = new Frame(table, balls.Select(Settle).ToArray())
        {
            CurrentPlayer = currentPlayer,
            CueBallInHand = cueBallInHand,
        };
        frame._scores[0] = scorePlayer0;
        frame._scores[1] = scorePlayer1;
        if (frame._balls[Rack.CueBall].Motion == MotionState.Potted) frame.PutCueBallInHand();
        frame.BallOn = frame.NextBallOn(colourOfChoice);
        return frame;
    }

    /// <summary>
    /// An independent copy of the frame as it stands. Playing shots on the copy does not
    /// affect the original, so it can be used to try a shot out before committing to it.
    /// </summary>
    public Frame Clone()
    {
        var copy = new Frame(Table, (BallState[])_balls.Clone())
        {
            CurrentPlayer = CurrentPlayer,
            CurrentBreak = CurrentBreak,
            BallOn = BallOn,
            CueBallInHand = CueBallInHand,
            IsOver = IsOver,
            Winner = Winner,
        };
        copy._scores[0] = _scores[0];
        copy._scores[1] = _scores[1];
        return copy;
    }

    // ---- Placing the cue ball ----

    /// <summary>True if the cue ball may be put at this position: inside the D and not touching another ball.</summary>
    public bool CanPlaceCueBall(Vec2 position, out string problem)
    {
        double baulkX = _spots[Rack.Brown].X;
        Vec2 fromBrownSpot = position - _spots[Rack.Brown];
        if (position.X > baulkX + 1e-9 || fromBrownSpot.Length > Rack.DRadius + 1e-9)
        {
            problem = "The cue ball must be placed inside the D.";
            return false;
        }

        for (int i = 1; i < _balls.Length; i++)
        {
            if (_balls[i].Motion == MotionState.Potted) continue;
            if ((_balls[i].Position - position).Length < Diameter)
            {
                problem = $"That would touch the {Rack.Name(i).ToLowerInvariant()}.";
                return false;
            }
        }

        problem = "";
        return true;
    }

    /// <summary>Moves the cue ball within the D. Only allowed while the cue ball is in hand.</summary>
    public void PlaceCueBall(Vec2 position)
    {
        if (IsOver) throw new InvalidOperationException("The frame is over.");
        if (!CueBallInHand) throw new InvalidOperationException("The cue ball is not in hand, so it cannot be moved.");
        if (!CanPlaceCueBall(position, out string problem)) throw new ArgumentException(problem, nameof(position));
        _balls[Rack.CueBall] = BallState.AtRest(position);
    }

    // ---- Playing a shot ----

    /// <summary>
    /// Plays one shot for the current player and updates the frame.
    /// </summary>
    /// <param name="speed">Speed the cue ball leaves at, in metres per second.</param>
    /// <param name="aimAngleRadians">Direction. 0 is straight up the table towards the black end.</param>
    /// <param name="tipSide">Left/right tip offset, -1 to +1 (0 = centre).</param>
    /// <param name="tipHeight">Tip height, -1 (bottom) to +1 (top); 0 = centre.</param>
    /// <param name="nominatedColour">
    /// After potting a red: the colour being played for (for example Rack.Black). If left
    /// out, the first colour the cue ball hits is taken as the choice.
    /// </param>
    public ShotResult PlayShot(
        double speed,
        double aimAngleRadians,
        double tipSide = 0.0,
        double tipHeight = 0.0,
        int? nominatedColour = null)
    {
        if (IsOver) throw new InvalidOperationException("The frame is over.");

        // Run the physics.
        var start = (BallState[])_balls.Clone();
        start[Rack.CueBall] = BallPhysics.Strike(speed, tipSide, tipHeight, aimAngleRadians, _balls[Rack.CueBall].Position);

        ShotPlayback playback = Simulation.Record(Table, start);
        IReadOnlyList<ShotEvent> events = playback.Events;
        double duration = playback.Duration;
        IReadOnlyList<BallState> end = playback.FinalBalls;

        // Ask the referee.
        int player = CurrentPlayer;
        BallOn ballOnBefore = BallOn;
        Ruling ruling = Referee.Judge(ballOnBefore, events, nominatedColour);

        // Update the table, the scores and the turn.
        for (int i = 0; i < _balls.Length; i++) _balls[i] = Settle(end[i]);
        string description = Apply(player, ballOnBefore, ruling);

        return new ShotResult(player, ballOnBefore, ruling, start, events, duration, description, playback);
    }

    private string Apply(int player, BallOn ballOnBefore, Ruling ruling)
    {
        int opponent = 1 - player;
        string who = $"Player {player + 1}";
        var text = new List<string>();

        CueBallInHand = false;

        // Scores.
        if (ruling.IsFoul)
        {
            _scores[opponent] += ruling.Penalty;
            text.Add($"FOUL by {who}. {string.Join(" ", ruling.Reasons)} {ruling.Penalty} points to Player {opponent + 1}.");
        }
        else if (ruling.Points > 0)
        {
            _scores[player] += ruling.Points;
            CurrentBreak += ruling.Points;
            string names = string.Join(" and ", ruling.Potted.Select(Rack.Name));
            text.Add($"{who} pots {names} for {ruling.Points}. Break: {CurrentBreak}.");
        }
        else
        {
            text.Add($"{who} does not pot anything.");
        }

        // Colours go back on their spots unless they were potted legally in the final
        // sequence (yellow to black). Reds never come back. Highest value is placed first.
        bool finalSequence = ballOnBefore.Kind == BallOnKind.Colour;
        foreach (int colour in ruling.Potted.Where(SnookerBall.IsColour).OrderByDescending(SnookerBall.Value))
        {
            bool staysDown = finalSequence && !ruling.IsFoul;
            if (!staysDown) Respot(colour);
        }

        // The cue ball comes back into the D after going in-off.
        if (_balls[Rack.CueBall].Motion == MotionState.Potted) PutCueBallInHand();

        // The frame ends on the final black: the first score or foul settles it.
        bool onFinalBlack = finalSequence && ballOnBefore.Ball == Rack.Black;
        if (onFinalBlack && (ruling.IsFoul || ruling.Points > 0))
        {
            if (_scores[0] != _scores[1])
            {
                IsOver = true;
                Winner = _scores[0] > _scores[1] ? 0 : 1;
                text.Add($"Frame over. Player {Winner + 1} wins {Math.Max(_scores[0], _scores[1])}-{Math.Min(_scores[0], _scores[1])}.");
                return string.Join(" ", text);
            }

            // Scores level: the black goes back on its spot and play goes on.
            Respot(Rack.Black);
            PutCueBallInHand();
            CurrentPlayer = opponent;
            CurrentBreak = 0;
            BallOn = BallOn.Colour(Rack.Black);
            text.Add($"Scores are level at {_scores[0]}, so the black is re-spotted. Player {CurrentPlayer + 1} to play.");
            return string.Join(" ", text);
        }

        // Who plays next, and at what?
        bool continues = !ruling.IsFoul && ruling.Points > 0;
        if (continues)
        {
            BallOn = NextBallOn(justPottedRed: ballOnBefore.Kind == BallOnKind.Red);
        }
        else
        {
            CurrentPlayer = opponent;
            CurrentBreak = 0;
            BallOn = NextBallOn(justPottedRed: false);
            text.Add($"Player {CurrentPlayer + 1} to play.");
        }

        return string.Join(" ", text);
    }

    private BallOn NextBallOn(bool justPottedRed)
    {
        if (justPottedRed) return BallOn.AnyColour;
        if (RedsRemaining > 0) return BallOn.Red;

        for (int colour = Rack.Yellow; colour <= Rack.Black; colour++)
            if (_balls[colour].Motion != MotionState.Potted) return BallOn.Colour(colour);

        return BallOn.Colour(Rack.Black); // nothing left; the frame-over check deals with this
    }

    // ---- Putting balls back ----

    private bool IsFree(Vec2 position, int ignoreBall)
    {
        for (int i = 0; i < _balls.Length; i++)
        {
            if (i == ignoreBall || _balls[i].Motion == MotionState.Potted) continue;
            if ((_balls[i].Position - position).Length < Diameter) return false;
        }
        return true;
    }

    /// <summary>
    /// Puts a colour back: on its own spot if that is free; otherwise on the highest-value
    /// spot that is free; otherwise as close to its own spot as possible, in a straight
    /// line towards the top cushion.
    /// </summary>
    private void Respot(int colour)
    {
        if (IsFree(_spots[colour], colour))
        {
            _balls[colour] = BallState.AtRest(_spots[colour]);
            return;
        }

        for (int other = Rack.Black; other >= Rack.Yellow; other--)
        {
            if (IsFree(_spots[other], colour))
            {
                _balls[colour] = BallState.AtRest(_spots[other]);
                return;
            }
        }

        const double step = 0.0005;
        foreach (double direction in new[] { 1.0, -1.0 }) // towards the top cushion first, then away from it
        {
            for (double x = _spots[colour].X; Math.Abs(x) <= Table.MaxX; x += direction * step)
            {
                var candidate = new Vec2(x, _spots[colour].Z);
                if (IsFree(candidate, colour))
                {
                    _balls[colour] = BallState.AtRest(candidate);
                    return;
                }
            }
        }

        throw new InvalidOperationException("There is no room to re-spot the ball. This should never happen.");
    }

    private void PutCueBallInHand()
    {
        CueBallInHand = true;
        double baulkX = _spots[Rack.Brown].X;

        // A few sensible places first, then a sweep over the whole D.
        var candidates = new List<Vec2>
        {
            new(baulkX, Rack.DRadius / 2.0),
            new(baulkX, -Rack.DRadius / 2.0),
            new(baulkX - Rack.DRadius / 2.0, 0.0),
        };
        for (double dx = 0.0; dx <= Rack.DRadius; dx += 0.01)
            for (double z = -Rack.DRadius; z <= Rack.DRadius; z += 0.01)
                candidates.Add(new Vec2(baulkX - dx, z));

        foreach (Vec2 candidate in candidates)
        {
            if (CanPlaceCueBall(candidate, out _))
            {
                _balls[Rack.CueBall] = BallState.AtRest(candidate);
                return;
            }
        }

        throw new InvalidOperationException("There is no room for the cue ball in the D. This should never happen.");
    }

    // A ball that is not potted is simply sitting still between shots.
    private static BallState Settle(BallState ball) =>
        ball.Motion == MotionState.Potted ? ball : BallState.AtRest(ball.Position);
}
