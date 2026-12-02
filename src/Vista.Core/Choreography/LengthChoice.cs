namespace Vista.Core.Choreography;

/// <summary>Which kind an emote's length is, and the length it starts with when another kind is chosen for it, from how long it lasts now; an endless one starts with one run.</summary>
public static class LengthChoice
{
    /// <summary>The kind <paramref name="length"/> is.</summary>
    public static EmoteLengthKind KindOf(EmoteLength length) =>
        length switch
        {
            EmoteLength.Times => EmoteLengthKind.Times,
            EmoteLength.Seconds => EmoteLengthKind.Seconds,
            _ => EmoteLengthKind.Open,
        };

    /// <summary>The length emote <paramref name="action"/> has once <paramref name="kind"/> is chosen for it.</summary>
    public static EmoteLength As(ActorSchedule schedule, int action, EmoteLengthKind kind) =>
        kind switch
        {
            EmoteLengthKind.Times => AsTimes(schedule, action),
            EmoteLengthKind.Seconds => AsSeconds(schedule, action),
            _ => new EmoteLength.Open(),
        };

    /// <summary>The whole number of runs nearest to how long the emote lasts, at least one.</summary>
    private static EmoteLength.Times AsTimes(ActorSchedule schedule, int action)
    {
        var run = schedule.RunOf((EmoteAction)schedule.Actor.Actions[action]);
        var runs = run.CountAt(Lasts(schedule, action));
        return new EmoteLength.Times(
            (int)Math.Max(Math.Round(runs, MidpointRounding.AwayFromZero), ActionEditing.MinTimes)
        );
    }

    /// <summary>The seconds the emote lasts.</summary>
    private static EmoteLength.Seconds AsSeconds(ActorSchedule schedule, int action) => new(Lasts(schedule, action));

    /// <summary>How long an emote goes on for after its turn, or one run for an endless one.</summary>
    private static double Lasts(ActorSchedule schedule, int action)
    {
        var (_, _, end, acts) = schedule.Blocks[action];
        return double.IsPositiveInfinity(end) ? schedule.RunEnd(action, acts) - acts : end - acts;
    }
}
