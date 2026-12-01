namespace Vista.Core.Choreography;

/// <summary>What an actor is doing, in words.</summary>
public static class Doing
{
    /// <summary>What <paramref name="moment"/> has the actor doing, with the emote's <paramref name="name"/> and which run of it when it has a number of them.</summary>
    public static string Words(ActorMoment moment, ActorSchedule schedule, string? name) =>
        moment.Activity switch
        {
            Activity.Walking => "Walking",
            Activity.Running => "Running",
            Activity.TurningLeft or Activity.TurningRight => "Turning",
            Activity.Emoting when moment.Emote is { } emote => Emoting(
                moment,
                schedule.RunOf(emote),
                emote,
                name ?? ""
            ),
            _ => "Standing",
        };

    private static string Emoting(ActorMoment moment, EmoteRun run, EmoteAction emote, string name)
    {
        if (emote.Length is not EmoteLength.Times { Count: > 1 and var count })
            return name;
        var done = (int)Math.Floor(Math.Max(moment.Into - run.Opening, 0.0) / run.Seconds);
        return FormattableString.Invariant($"{name} {Math.Min(done + 1, count)} of {count}");
    }
}
