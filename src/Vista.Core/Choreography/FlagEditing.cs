namespace Vista.Core.Choreography;

/// <summary>Edits to an actor's target, expression and sitting flags, each giving the same actor back when nothing changes.</summary>
public static class FlagEditing
{
    private static readonly Lane<ActorTarget> Targets = new(
        a => a.Targets,
        (a, points) => a with { Targets = points },
        ActorTarget.Nobody
    );

    private static readonly Lane<ActorExpression> Expressions = new(
        a => a.Expressions,
        (a, points) => a with { Expressions = points },
        ActorExpression.None
    );

    private static readonly Lane<ActorSitting> Sittings = new(
        a => a.Sitting,
        (a, points) => a with { Sitting = points },
        ActorSitting.Standing
    );

    /// <summary>Sets the target from <paramref name="time"/>, returning the actor and the flag's index, or the actor and -1 when nothing changes, as for nobody where no flag holds.</summary>
    public static (Actor Actor, int Flag) AddTarget(Actor actor, double time, ActorTarget target) =>
        Add(Targets, actor, time, target);

    /// <summary>Sets the expression from <paramref name="time"/>, returning the actor and the flag's index, or the actor and -1 when nothing changes, as for none where no flag holds.</summary>
    public static (Actor Actor, int Flag) AddExpression(Actor actor, double time, ActorExpression expression) =>
        Add(Expressions, actor, time, expression);

    /// <summary>Sets the sitting from <paramref name="time"/>, returning the actor and the flag's index, or the actor and -1 when nothing changes, as for standing where no flag holds.</summary>
    public static (Actor Actor, int Flag) AddSitting(Actor actor, double time, ActorSitting sitting) =>
        Add(Sittings, actor, time, sitting.Fitted());

    /// <summary>Gives a target flag another target.</summary>
    public static Actor SetTarget(Actor actor, int flag, ActorTarget target) => Set(Targets, actor, flag, target);

    /// <summary>Gives an expression flag another expression.</summary>
    public static Actor SetExpression(Actor actor, int flag, ActorExpression expression) =>
        Set(Expressions, actor, flag, expression);

    /// <summary>Gives a sitting flag another sitting.</summary>
    public static Actor SetSitting(Actor actor, int flag, ActorSitting sitting) =>
        Set(Sittings, actor, flag, sitting.Fitted());

    /// <summary>Moves a flag to <paramref name="time"/>, replacing any already there on its row, and returns its new index.</summary>
    public static (Actor Actor, int Flag) Move(Actor actor, FlagAt flag, double time) =>
        On(
            flag.Lane,
            lane => Move(lane, actor, flag.Index, time),
            lane => Move(lane, actor, flag.Index, time),
            lane => Move(lane, actor, flag.Index, time)
        );

    /// <summary>Takes a flag away.</summary>
    public static Actor Delete(Actor actor, FlagAt flag) =>
        On(
            flag.Lane,
            lane => Delete(lane, actor, flag.Index),
            lane => Delete(lane, actor, flag.Index),
            lane => Delete(lane, actor, flag.Index)
        );

    /// <summary>How many flags an actor has on <paramref name="lane"/>.</summary>
    public static int Count(Actor actor, FlagLane lane) =>
        On(
            lane,
            targets => targets.Of(actor).Count,
            expressions => expressions.Of(actor).Count,
            sittings => sittings.Of(actor).Count
        );

    /// <summary>What <paramref name="targets"/>, <paramref name="expressions"/> or <paramref name="sittings"/> gives for its row, whichever <paramref name="lane"/> is.</summary>
    private static TResult On<TResult>(
        FlagLane lane,
        Func<Lane<ActorTarget>, TResult> targets,
        Func<Lane<ActorExpression>, TResult> expressions,
        Func<Lane<ActorSitting>, TResult> sittings
    ) =>
        lane switch
        {
            FlagLane.Target => targets(Targets),
            FlagLane.Expression => expressions(Expressions),
            FlagLane.Sitting => sittings(Sittings),
            _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, "There's no such row of flags."),
        };

    private static (Actor Actor, int Flag) Add<T>(Lane<T> lane, Actor actor, double time, T value)
        where T : notnull
    {
        var points = lane.Of(actor);
        if (Equals(value, lane.None) && points.IndexAt(time) is null)
            return (actor, -1);
        var (added, flag) = points.Add(time, value);
        return flag < 0 ? (actor, -1) : (lane.With(actor, added), flag);
    }

    private static (Actor Actor, int Flag) Move<T>(Lane<T> lane, Actor actor, int flag, double time)
        where T : notnull
    {
        var points = lane.Of(actor);
        if (!Has(points, flag))
            return (actor, flag);
        var (moved, index) = points.Move(flag, time);
        return moved.Equals(points) ? (actor, flag) : (lane.With(actor, moved), index);
    }

    private static Actor Set<T>(Lane<T> lane, Actor actor, int flag, T value)
        where T : notnull
    {
        var points = lane.Of(actor);
        return !Has(points, flag) || Equals(points.Points[flag].Value, value)
            ? actor
            : lane.With(actor, points.Set(flag, value));
    }

    private static Actor Delete<T>(Lane<T> lane, Actor actor, int flag)
        where T : notnull
    {
        var points = lane.Of(actor);
        return Has(points, flag) ? lane.With(actor, points.Delete(flag)) : actor;
    }

    private static bool Has<T>(ChangePoints<T> points, int flag)
        where T : notnull => flag >= 0 && flag < points.Count;

    /// <summary>How a row's flags are read from and written to an actor, and the value that means nothing is set.</summary>
    private sealed record Lane<T>(Func<Actor, ChangePoints<T>> Of, Func<Actor, ChangePoints<T>, Actor> With, T None)
        where T : notnull;
}
