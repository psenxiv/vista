#if DEBUG
using Vista.Core.Choreography;

namespace Vista.Core.SelfTest;

/// <summary>What an actor's body is to play at one time: what it's for, when that play of it began in seconds, the game's timeline, null when it isn't known, and the opening the game plays before it, 0 for none.</summary>
public readonly record struct AskedAnimation(string Action, double Began, ushort? Main, ushort Opening = 0)
{
    public const string Walk = "walk";
    public const string Run = "run";
    public const string Emote = "emote";
    public const string Sit = "sit";

    /// <summary>What <paramref name="schedule"/> asks for at <paramref name="time"/>, or null when nothing is judged: standing, turning on the spot, or an emote played once that the game is about to end or has.</summary>
    public static AskedAnimation? At(
        ActorSchedule schedule,
        double time,
        ushort walk,
        ushort run,
        Func<uint, GameEmote?> emotes,
        Func<SeatKind, SeatEmotes?> seats
    )
    {
        var moment = schedule.At(time);
        switch (moment.Activity)
        {
            case Activity.Walking:
                return new AskedAnimation(Walk, moment.Began, walk);
            case Activity.Running:
                return new AskedAnimation(Run, moment.Began, run);
            case Activity.Emoting when moment is { Emote: { } action, ActionIndex: { } index }:
                if (emotes(action.Emote) is not { } emote)
                    return new AskedAnimation(Emote, moment.Began, null);
                if (!emote.Loops)
                {
                    var length = schedule.FullRunOf(index);
                    moment = moment.InItsRun(length);
                    // The game fades back to standing before the animation's own end, until the next run starts it again.
                    if (moment.Into > length.EndOf(1) - GameEnd.Lead - GameEnd.Margin)
                        return null;
                }

                return Of(Emote, moment.Began, emote, schedule.VersionOf(index));
            case Activity.Standing
                when schedule.Actor.Sitting.IndexAt(time) is { } flag
                    && schedule.Actor.Sitting.Points[flag] is { Value.Kind: { } kind, Time: var sat }:
                return seats(kind) is { } seat && emotes(seat.Sit) is { } sit
                    ? Of(Sit, sat, sit, new EmoteVersion(sit.Id, false))
                    : new AskedAnimation(Sit, sat, null);
            default:
                return null;
        }
    }

    private static AskedAnimation Of(string action, double began, GameEmote emote, EmoteVersion version)
    {
        var (_, main, opening) = emote.Timelines(version);
        return new AskedAnimation(action, began, main, opening);
    }
}
#endif
