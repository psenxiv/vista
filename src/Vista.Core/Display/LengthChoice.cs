using Vista.Core.Choreography;

namespace Vista.Core.Display;

/// <summary>The length an emote starts with when another kind of length is chosen for it, from how long it lasts now; an endless one starts with one run.</summary>
public static class LengthChoice
{
    /// <summary>The whole number of runs nearest to how long the emote lasts, at least one.</summary>
    public static EmoteLength.Times AsTimes(ActorSchedule schedule, int action)
    {
        var run = schedule.RunOf((EmoteAction)schedule.Actor.Actions[action]);
        var runs = run.CountAt(Lasts(schedule, action));
        return new EmoteLength.Times(
            (int)Math.Max(Math.Round(runs, MidpointRounding.AwayFromZero), ActionEditing.MinTimes)
        );
    }

    /// <summary>The seconds the emote lasts.</summary>
    public static EmoteLength.Seconds AsSeconds(ActorSchedule schedule, int action) => new(Lasts(schedule, action));

    /// <summary>How long an emote goes on for after its turn, or one run for an endless one.</summary>
    private static double Lasts(ActorSchedule schedule, int action)
    {
        var (_, _, end, acts) = schedule.Blocks[action];
        return double.IsPositiveInfinity(end) ? schedule.RunEnd(action, acts) - acts : end - acts;
    }
}
