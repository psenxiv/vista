namespace Vista.Core.Choreography;

/// <summary>Edits to an actor's targets, each giving the same actor back when nothing changes.</summary>
public static class TargetEditing
{
    /// <summary>Sets the target from <paramref name="time"/>, returning the actor and the flag's index, or the actor and -1 when nothing changes, as for nobody where no flag holds.</summary>
    public static (Actor Actor, int Flag) Add(Actor actor, double time, ActorTarget target)
    {
        if (target is TargetNobody && actor.Targets.IndexAt(time) is null)
            return (actor, -1);
        var (targets, flag) = actor.Targets.Add(time, target);
        return flag < 0 ? (actor, -1) : (actor with { Targets = targets }, flag);
    }

    /// <summary>Moves a flag to <paramref name="time"/>, replacing any already there, and returns its new index.</summary>
    public static (Actor Actor, int Flag) Move(Actor actor, int flag, double time)
    {
        if (!Has(actor, flag))
            return (actor, flag);
        var (targets, moved) = actor.Targets.Move(flag, time);
        return targets.Equals(actor.Targets) ? (actor, flag) : (actor with { Targets = targets }, moved);
    }

    /// <summary>Gives a flag another target.</summary>
    public static Actor Set(Actor actor, int flag, ActorTarget target) =>
        !Has(actor, flag) || actor.Targets.Points[flag].Value == target
            ? actor
            : actor with
            {
                Targets = actor.Targets.Set(flag, target),
            };

    /// <summary>Takes a flag away.</summary>
    public static Actor Delete(Actor actor, int flag) =>
        Has(actor, flag) ? actor with { Targets = actor.Targets.Delete(flag) } : actor;

    private static bool Has(Actor actor, int flag) => flag >= 0 && flag < actor.Targets.Count;
}
