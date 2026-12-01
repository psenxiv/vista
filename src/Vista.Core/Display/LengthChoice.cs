using Vista.Core.Blocking;

namespace Vista.Core.Display;

/// <summary>The length an emote starts with when another kind of length is chosen for it, from how long it lasts now; an endless one starts with one run.</summary>
public static class LengthChoice
{
    /// <summary>The whole number of runs nearest to how long the emote lasts, at least one.</summary>
    public static EmoteLength.Times AsTimes(ActorSchedule schedule, int order)
    {
        var run = schedule.RunOf((EmoteOrder)schedule.Actor.Orders[order]);
        var runs = (Lasts(schedule, order) - run.Opening) / run.Seconds;
        return new EmoteLength.Times((int)Math.Max(Math.Round(runs, MidpointRounding.AwayFromZero), 1.0));
    }

    /// <summary>The seconds the emote lasts.</summary>
    public static EmoteLength.Seconds AsSeconds(ActorSchedule schedule, int order) => new(Lasts(schedule, order));

    /// <summary>How long an emote goes on for after its turn, or one run for an endless one.</summary>
    private static double Lasts(ActorSchedule schedule, int order)
    {
        var (_, _, end, acts) = schedule.Blocks[order];
        return double.IsPositiveInfinity(end) ? schedule.RunEnd(order, acts) - acts : end - acts;
    }
}
