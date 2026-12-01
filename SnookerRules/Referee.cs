using SnookerPhysics;

namespace SnookerRules;

/// <summary>The referee's decision on one shot.</summary>
/// <param name="IsFoul">True if the shot broke a rule.</param>
/// <param name="Reasons">Plain-English reasons for the foul (empty for a legal shot).</param>
/// <param name="Points">Points the player scored (zero for a foul or a miss).</param>
/// <param name="Penalty">Points awarded to the opponent (zero for a legal shot).</param>
/// <param name="FirstBallHit">The first ball the cue ball touched, or null if it hit nothing.</param>
/// <param name="Potted">Every ball that went into a pocket, in order. May include the cue ball (0).</param>
/// <param name="NominatedColour">When any colour was allowed: the colour the player was playing for, if known.</param>
public sealed record Ruling(
    bool IsFoul,
    IReadOnlyList<string> Reasons,
    int Points,
    int Penalty,
    int? FirstBallHit,
    IReadOnlyList<int> Potted,
    int? NominatedColour);

/// <summary>
/// Decides whether a shot was legal and what it scored. It only looks at what happened
/// (the list of events from the physics) and which ball was "on". It does not move any
/// balls or keep score: <see cref="Frame"/> does that.
/// </summary>
public static class Referee
{
    /// <summary>The smallest penalty for any foul.</summary>
    public const int MinimumPenalty = 4;

    /// <param name="ballOn">What the player was required to hit first.</param>
    /// <param name="events">Everything that happened in the shot, from <see cref="Simulation.Events"/>.</param>
    /// <param name="nominatedColour">
    /// Only matters when any colour is allowed: the colour the player declared. If left
    /// out, the first colour the cue ball hits is taken as the player's choice.
    /// </param>
    public static Ruling Judge(BallOn ballOn, IReadOnlyList<ShotEvent> events, int? nominatedColour = null)
    {
        if (nominatedColour is int declared && !SnookerBall.IsColour(declared))
            throw new ArgumentOutOfRangeException(nameof(nominatedColour), "Must be one of the six colours.");

        // What happened?
        int? firstHit = null;
        var potted = new List<int>();
        foreach (ShotEvent e in events)
        {
            if (firstHit is null && e.Kind == ShotEventKind.BallHitsBall)
            {
                if (e.Ball == Rack.CueBall) firstHit = e.OtherBall;
                else if (e.OtherBall == Rack.CueBall) firstHit = e.Ball;
            }
            if (e.Kind == ShotEventKind.BallPotted) potted.Add(e.Ball);
        }

        // Which single colour, if any, was the player going for?
        int? targetColour = ballOn.Kind switch
        {
            BallOnKind.Colour => ballOn.Ball,
            BallOnKind.AnyColour => nominatedColour ?? (firstHit is int hit && SnookerBall.IsColour(hit) ? hit : null),
            _ => null,
        };

        bool IsOn(int ball) => ballOn.Kind == BallOnKind.Red ? SnookerBall.IsRed(ball) : ball == targetColour;

        // The value of the ball on. If any colour was allowed and the player never made a
        // choice clear, the rules charge the full seven.
        int valueOn = ballOn.Kind switch
        {
            BallOnKind.Red => 1,
            _ => targetColour is int target ? SnookerBall.Value(target) : 7,
        };

        var reasons = new List<string>();
        int worst = valueOn; // the highest-value ball involved in any foul

        if (firstHit is null)
        {
            reasons.Add("The cue ball did not hit any ball.");
        }
        else if (!IsOn(firstHit.Value))
        {
            reasons.Add($"The cue ball hit the {Describe(firstHit.Value)} first, but the ball on was {Describe(ballOn, targetColour)}.");
            worst = Math.Max(worst, SnookerBall.Value(firstHit.Value));
        }

        foreach (int ball in potted)
        {
            if (ball == Rack.CueBall)
            {
                reasons.Add("The cue ball went into a pocket.");
            }
            else if (!IsOn(ball))
            {
                reasons.Add($"The {Describe(ball)} was potted, but the ball on was {Describe(ballOn, targetColour)}.");
                worst = Math.Max(worst, SnookerBall.Value(ball));
            }
        }

        if (reasons.Count > 0)
        {
            int penalty = Math.Max(MinimumPenalty, worst);
            return new Ruling(true, reasons, 0, penalty, firstHit, potted, targetColour);
        }

        // A legal shot: every potted ball was on. (Several reds can go in at once.)
        int points = potted.Sum(SnookerBall.Value);
        return new Ruling(false, reasons, points, 0, firstHit, potted, targetColour);
    }

    private static string Describe(int ball) =>
        SnookerBall.IsRed(ball) ? "red" : Rack.Name(ball).ToLowerInvariant();

    private static string Describe(BallOn ballOn, int? targetColour) => ballOn.Kind switch
    {
        BallOnKind.Red => "a red",
        BallOnKind.AnyColour when targetColour is null => "a colour",
        _ => $"the {Rack.Name(targetColour!.Value).ToLowerInvariant()}",
    };
}
