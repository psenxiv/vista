namespace Vista.Core.Choreography;

/// <summary>Whether an actor's weapon is out, as their emotes leave it.</summary>
public static class Weapon
{
    /// <summary>Out or away as the last emote begun by <paramref name="time"/> that draws or sheathes it left it, or null when none has, so it's as it was.</summary>
    public static bool? At(ActorSchedule schedule, double time, Func<uint, WeaponChange> change)
    {
        bool? drawn = null;
        for (var i = 0; i < schedule.Blocks.Count && schedule.Blocks[i].Acts <= time; i++)
            if (schedule.Actor.Actions[i] is EmoteAction emote)
                drawn = change(emote.Emote) switch
                {
                    WeaponChange.Draws => true,
                    WeaponChange.Sheathes => false,
                    _ => drawn,
                };
        return drawn;
    }
}
