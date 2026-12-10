namespace Vista.Core.Choreography;

/// <summary>What an actor does at one time: the moment, the emote and its run, whether the weapon is out (null as it was), the targets looked and aimed at, and the expression's emote id, null for the game's own face.</summary>
public readonly record struct ActorDirection(
    ActorMoment Moment,
    GameEmote? Emote,
    EmoteRun Run,
    bool? WeaponDrawn,
    ActorTarget? Gaze,
    ActorTarget? Aim,
    uint? Face
)
{
    /// <summary>Which animation is shown, started afresh when it changes.</summary>
    public AnimationKey Key =>
        new(Moment.Activity, Moment.Emote?.Emote, Moment.Emote?.Skip ?? 0.0, Aim is not null, Moment.Began);

    /// <summary>What an actor with <paramref name="schedule"/> does at <paramref name="time"/>, their emotes found in <paramref name="emotes"/>.</summary>
    public static ActorDirection At(ActorSchedule schedule, double time, Func<uint, GameEmote?> emotes)
    {
        var moment = schedule.At(time);
        var emote = moment.Emote is { } action ? emotes(action.Emote) : null;
        var run = moment is { Emote: not null, ActionIndex: { } emoting } ? schedule.FullRunOf(emoting) : default;
        // The game plays an emote that doesn't loop once, so one played again is played afresh each run.
        if (emote is { Loops: false })
            moment = moment.InItsRun(run);
        var weapon = Weapon.At(schedule, time, id => emotes(id)?.Weapon ?? WeaponChange.None);
        var face = schedule.ExpressionAt(time) is { Emote: not 0 } expression ? expression.Emote : (uint?)null;
        var aim = moment.ActionIndex is { } index ? schedule.AimOf(index) : null;
        return new ActorDirection(moment, emote, run, weapon, schedule.TargetAt(time), aim, face);
    }
}
