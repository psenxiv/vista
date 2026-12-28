#if DEBUG
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>Whether each of <paramref name="actors"/> is where the schedule has them, on the ground there, in every frame <paramref name="check"/> reads.</summary>
public sealed class SelfTestPlaces(string check, params IReadOnlyList<string> actors)
{
    private readonly SelfTestFrames frames = new(check, actors);
    private readonly SelfTestWorst level = new("y on the level");
    private readonly SelfTestWorst height = new("y in height");
    private readonly SelfTestWorst facing = new("rad");

    /// <summary>The largest errors read, for the log.</summary>
    public string Facts => $"{check}: largest {level}, {height}, {facing}; {frames.Failed} of {frames.Judged} failed";

    /// <summary>Judges <paramref name="actor"/>, <paramref name="scheduled"/> at <paramref name="time"/> with the <paramref name="ground"/> found there, null when none is in reach, by what was then <paramref name="read"/>.</summary>
    public void Check(string actor, double time, ActorMoment scheduled, float? ground, ActorRead? read)
    {
        if (read is not { } now)
        {
            frames.Judge(actor, time, "not read");
            return;
        }

        var place = scheduled.Position;
        var aside = Vector2.Distance(new Vector2(place.X, place.Z), new Vector2(now.Position.X, now.Position.Z));
        var stands = Height(scheduled, ground);
        var off = MathF.Abs(now.Position.Y - stands);
        var turned = MathF.Abs(Angles.Delta(scheduled.Rotation, now.Rotation));
        level.See(actor, time, aside);
        height.See(actor, time, off);
        facing.See(actor, time, turned);
        frames.Judge(
            actor,
            time,
                // Written as "not within", so a reading that isn't a number is too far.
                !(aside <= SelfTestStageRules.PlaceDistance)
                    ? Invariant(
                        $"{aside:0.000} y off on the level, expected within {SelfTestStageRules.PlaceDistance:0.##} y"
                    )
                : !(off <= SelfTestStageRules.PlaceDistance)
                    ? Invariant(
                        $"height {now.Position.Y:0.000}, expected {stands:0.000} within {SelfTestStageRules.PlaceDistance:0.##} y"
                    )
                : !(turned <= SelfTestTimelineRules.FacingRadians)
                    ? Invariant(
                        $"facing {now.Rotation:0.000}, expected {scheduled.Rotation:0.000} within {SelfTestTimelineRules.FacingRadians:0.##} rad"
                    )
                : null
        );
    }

    /// <summary>The check's result; each actor must have been judged in at least <paramref name="least"/> frames.</summary>
    public SelfTestResult Result(int least = 1) =>
        frames.Result(
            Invariant(
                $"within {level.Off:0.000} y on the level, {height.Off:0.000} y in height, {facing.Off:0.000} rad"
            ),
            least
        );

    /// <summary>The height an actor is to stand at: the ground's when they stand on it and it's in reach, otherwise the schedule's own.</summary>
    private static float Height(ActorMoment scheduled, float? ground) =>
        scheduled.Grounded && ground is { } found && MathF.Abs(found - scheduled.Position.Y) <= Footing.Reach
            ? found
            : scheduled.Position.Y;
}
#endif
