using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Display;
using Vista.Core.Editing;

namespace Vista.Core.Choreography;

/// <summary>Edits of an actor's actions: each works from where the schedule draws them and gives a new actor, or the same one when nothing changes or a number isn't finite.</summary>
public static class ActionEditing
{
    /// <summary>The fewest and most runs an emote can be given.</summary>
    public const int MinTimes = 1;
    public const int MaxTimes = 99;

    /// <summary>The latest an action's own start can be, a day in seconds, and the furthest a mark or a start can be along each axis, in yalms.</summary>
    internal const double MaxStart = 86400.0;
    internal const float MaxCoordinate = 100000f;

    /// <summary>The least and most seconds an emote can be given.</summary>
    public const double MinSeconds = 0.1;
    public const double MaxSeconds = 600.0;

    /// <summary>The least and most a move's own speed can be, in yalms a second.</summary>
    public const float MinSpeed = 0.1f;
    public const float MaxSpeed = 20f;

    /// <summary>The least and most an action's own turn speed can be, in radians a second.</summary>
    public const float MinTurnSpeed = 10f * Angles.Degree;
    public const float MaxTurnSpeed = 1440f * Angles.Degree;

    /// <summary>Adds <paramref name="action"/>, whatever its own start, joined after the last, or after an open emote's first run; the first starts at 0. With the index it has, or −1 when nothing is added.</summary>
    public static (Actor Actor, int ActionIndex) Add(ActorSchedule s, ActorAction action)
    {
        if (Held(action) is not { } added)
            return (s.Actor, -1);
        var start = s.Blocks.Count == 0 ? 0.0 : StartAfter(s, s.Blocks.Count - 1);
        return (s.Actor with { Actions = [.. s.Actor.Actions, added with { Start = start }] }, s.Blocks.Count);
    }

    /// <summary>Puts an action beside another in the order, those it leaves closing up and an open emote keeping its first run. Before one it takes that one's start and has it joined; after one it's joined to it, or after an open emote starts where that ended. With the index it has.</summary>
    public static (Actor Actor, int ActionIndex) Reorder(ActorSchedule s, int action, TimelineSlot to)
    {
        if (!to.Moves(action))
            return (s.Actor, action);
        var moved = s.Actor.Actions[action];
        var actions = s.Actor.Actions.ToList();
        if (moved.Start is not null && action + 1 < actions.Count && actions[action + 1].Start is null)
            actions[action + 1] = actions[action + 1] with { Start = s.Blocks[action].Start };
        actions.RemoveAt(action);
        var rest = s.With(s.Actor with { Actions = actions });
        var index = to.Place > action ? to.Place - 1 : to.Place;
        var start = to.After ? StartAfter(rest, index - 1) : actions[index].Start;
        actions.Insert(index, moved with { Start = start });
        var actor = s.Actor with { Actions = actions };
        if (IsOpen(moved) && index + 1 < actions.Count)
            actor = WithRoomForARun(s, actor, index, rest.Blocks[index].Start);
        var were = Enumerable.Range(0, actions.Count).ToList();
        were.RemoveAt(action);
        were.Insert(index, action);
        actor = WithOpenEmotesKept(s, actor, were);
        return (JoinedWhereTouching(s, actor, index, were), index);
    }

    /// <summary>When an action would start once put in another place in the order.</summary>
    public static double StartReordered(ActorSchedule s, int action, TimelineSlot to)
    {
        var (actor, index) = Reorder(s, action, to);
        return s.With(actor).Blocks[index].Start;
    }

    /// <summary>Moves a block by <paramref name="by"/> seconds from where it's drawn, with its chain, or with everything after it for <paramref name="rest"/>; within <paramref name="snap"/> seconds of where a run of an open emote before it ends, it goes there, and with no snap an open emote's first run may be cut short.</summary>
    public static Actor Drag(ActorSchedule s, int action, double by, bool rest, double snap)
    {
        if (!double.IsFinite(by) || !double.IsFinite(snap) || by == 0.0)
            return s.Actor;
        var drawn = s.Blocks[action].Start;
        var cut = snap <= 0.0;
        var earliest = action == 0 ? 0.0 : LeastEnd(s, action - 1, cut);
        var latest = Math.Min(rest ? MaxStart : drawn + RoomAfter(s, action, cut), Math.Max(MaxStart, drawn));
        var start = Math.Clamp(Snapped(s, action, drawn + by, snap), earliest, latest);
        if (Same(start, drawn))
            return s.Actor;

        var actions = s.Actor.Actions.ToArray();
        var joins = action > 0 && !IsOpen(actions[action - 1]) && Same(start, earliest);
        actions[action] = actions[action] with { Start = joins ? null : start };
        // One pushed against the one before it goes along joined to it, since its own start no longer says anything.
        for (var i = action + 1; rest && i < actions.Length; i++)
            if (actions[i].Start is not null)
                actions[i] = actions[i] with { Start = Touches(s, i - 1) ? null : s.Blocks[i].Start + (start - drawn) };
        return JoinedWhereTouching(s, s.Actor with { Actions = actions }, action);
    }

    /// <summary>Moves an emote's right edge to <paramref name="end"/>, as near as there's room: to the end of the nearest run for <paramref name="whole"/>, or anywhere.</summary>
    public static Actor Resize(ActorSchedule s, int action, double end, bool whole)
    {
        if (
            s.Actor.Actions[action] is not EmoteAction emote
            || !double.IsFinite(end)
            || Same(end, s.Blocks[action].End)
        )
            return s.Actor;
        var wanted = end - s.Blocks[action].Acts;
        var room = LatestEnd(s, action, cut: !whole) - s.Blocks[action].Acts;
        EmoteLength? length = whole ? NearestRuns(s.RunOf(action), wanted, room) : NearestSeconds(wanted, room);
        if (length is null || SameLength(length, emote.Length))
            return s.Actor;
        return JoinedWhereTouching(s, With(s.Actor, action, emote with { Length = length }), action);
    }

    /// <summary>Takes an action away. The next keeps how it starts, except that one joined as the first, or left after an open emote, starts where it was drawn.</summary>
    public static Actor Delete(ActorSchedule s, int action)
    {
        var actions = s.Actor.Actions.ToList();
        actions.RemoveAt(action);
        var actor = s.Actor with { Actions = actions };
        if (action == actions.Count)
            return actor;
        var keeps = action == 0 ? actions[action].Start is not null : !IsOpen(actions[action - 1]);
        return keeps ? actor : WithStart(actor, action, s.Blocks[action + 1].Start);
    }

    /// <summary>Takes out every one of <paramref name="actions"/> the actor has, as deleting each in turn does.</summary>
    public static Actor Delete(ActorSchedule s, IEnumerable<int> actions)
    {
        foreach (var action in actions.Distinct().Where(a => a >= 0 && a < s.Blocks.Count).OrderDescending())
            s = s.With(Delete(s, action));
        return s.Actor;
    }

    /// <summary>Moves a move's mark.</summary>
    public static Actor SetMark(ActorSchedule s, int action, Vector3 mark, bool floats = false) =>
        s.Actor.Actions[action] is MoveAction move
            ? Changed(s, action, move with { Mark = mark, Floats = floats })
            : s.Actor;

    /// <summary>Makes a move a walk or a run, at that gait's speed when it was the other.</summary>
    public static Actor SetGait(ActorSchedule s, int action, Gait gait) =>
        s.Actor.Actions[action] is MoveAction move && move.Gait != gait
            ? Changed(s, action, move with { Gait = gait, Speed = null })
            : s.Actor;

    /// <summary>Gives a move its own speed, held to the limits, or null for its gait's.</summary>
    public static Actor SetSpeed(ActorSchedule s, int action, float? speed) =>
        s.Actor.Actions[action] is MoveAction move ? Changed(s, action, move with { Speed = speed }) : s.Actor;

    /// <summary>Gives a move its own speed of turning as it sets off, held to the limits, or null for the usual one.</summary>
    public static Actor SetSetOffSpeed(ActorSchedule s, int action, float? speed) =>
        s.Actor.Actions[action] is MoveAction move ? Changed(s, action, move with { SetOffSpeed = speed }) : s.Actor;

    /// <summary>Has an emote begin <paramref name="seconds"/> into itself, from none to all but the shortest a run counts as of its first run; an open one keeps its first run before the next action.</summary>
    public static Actor SetSkip(ActorSchedule s, int action, double seconds)
    {
        if (s.Actor.Actions[action] is not EmoteAction emote || !double.IsFinite(seconds))
            return s.Actor;
        var actor = Changed(s, action, emote with { Skip = s.SkipOf(action, seconds) });
        return IsOpen(emote) && action + 1 < s.Blocks.Count && !ReferenceEquals(actor, s.Actor)
            ? WithRoomForARun(s, actor, action, s.Blocks[action + 1].Start)
            : actor;
    }

    /// <summary>Gives an action its own turn speed, held to the limits, or null for the usual one.</summary>
    public static Actor SetTurnSpeed(ActorSchedule s, int action, float? speed) =>
        Changed(s, action, s.Actor.Actions[action] with { TurnSpeed = speed });

    /// <summary>Gives an action a rotation to turn to, wrapped, or null for none.</summary>
    public static Actor SetRotation(ActorSchedule s, int action, float? rotation) =>
        Changed(s, action, s.Actor.Actions[action] with { Rotation = rotation });

    /// <summary>Gives an emote a length, held to the limits; after one made open the next action has its own start, where it's drawn, and one no longer open has it joined if they touch.</summary>
    public static Actor SetLength(ActorSchedule s, int action, EmoteLength length)
    {
        if (s.Actor.Actions[action] is not EmoteAction emote)
            return s.Actor;
        var actor = Changed(s, action, emote with { Length = length });
        var opened = !ReferenceEquals(actor, s.Actor) && length is EmoteLength.Open;
        if (opened && action + 1 < s.Blocks.Count)
            return WithStart(actor, action + 1, s.Blocks[action + 1].Start);
        if (!IsOpen(emote) || IsOpen(actor.Actions[action]) || action + 1 == s.Blocks.Count)
            return actor;
        // One it pushes keeps its own start, to go back to.
        var ends = s.With(actor).Blocks[action].End;
        return Same(actor.Actions[action + 1].Start!.Value, ends) ? WithStart(actor, action + 1, null) : actor;
    }

    /// <summary>Moves where the actor starts, with the rotation wrapped.</summary>
    public static Actor MoveStart(ActorSchedule s, Vector3 position, float rotation, bool floats = false)
    {
        if (!InReach(position) || !float.IsFinite(rotation))
            return s.Actor;
        var moved = s.Actor with { Position = position, Rotation = Turning.Wrap(rotation), Floats = floats };
        return moved == s.Actor ? s.Actor : moved;
    }

    /// <summary>The length an emote is added with: open for one the game loops, or one run.</summary>
    public static EmoteLength StartingLength(bool gameLoops) =>
        gameLoops ? new EmoteLength.Open() : new EmoteLength.Times(1);

    /// <summary>True when every number of <paramref name="action"/> is finite and within the limits, its rotation wrapped or not.</summary>
    internal static bool InLimits(ActorAction action) =>
        action.Start is not (< 0.0 or double.NaN or > MaxStart)
        && Held(action) is { } held
        && held with { Rotation = action.Rotation } == action;

    /// <summary>True when every coordinate of <paramref name="place"/> is finite and within the limit.</summary>
    internal static bool InReach(Vector3 place) =>
        Vectors.IsFinite(place)
        && MathF.Max(MathF.Max(MathF.Abs(place.X), MathF.Abs(place.Y)), MathF.Abs(place.Z)) <= MaxCoordinate;

    /// <summary>True when the first action has a start of its own, and so has each after an open emote.</summary>
    internal static bool StartsAllowed(IReadOnlyList<ActorAction> actions)
    {
        for (var i = 0; i < actions.Count; i++)
            if (actions[i].Start is null && (i == 0 || IsOpen(actions[i - 1])))
                return false;
        return true;
    }

    private static bool IsOpen(ActorAction action) => action is EmoteAction { Length: EmoteLength.Open };

    private static bool Same(double a, double b) => Math.Abs(a - b) < TimelineLength.SameSeconds;

    private static Actor With(Actor actor, int action, ActorAction changed) =>
        actor with
        {
            Actions = ListEdit.Replace(actor.Actions, action, changed),
        };

    private static Actor WithStart(Actor actor, int action, double? start) =>
        With(actor, action, actor.Actions[action] with { Start = start });

    /// <summary>The last action of the chain <paramref name="action"/> is in.</summary>
    private static int ChainEnd(ActorSchedule s, int action)
    {
        var actions = s.Actor.Actions;
        while (action + 1 < actions.Count && actions[action + 1].Start is null)
            action++;
        return action;
    }

    /// <summary>The soonest an action can end: an open emote with its first run done, or when it may be <paramref name="cut"/> the least an emote can last, unless it ends before that already.</summary>
    private static double LeastEnd(ActorSchedule s, int action, bool cut)
    {
        var block = s.Blocks[action];
        if (!IsOpen(s.Actor.Actions[action]))
            return block.End;
        return Math.Min(block.End, cut ? block.Acts + MinSeconds : s.RunEnd(action, 0.0));
    }

    /// <summary>How far right the chain from <paramref name="action"/> can move before it meets the next block.</summary>
    private static double RoomAfter(ActorSchedule s, int action, bool cut)
    {
        var last = ChainEnd(s, action);
        return last + 1 < s.Blocks.Count ? s.Blocks[last + 1].Start - LeastEnd(s, last, cut) : double.PositiveInfinity;
    }

    /// <summary>The latest an emote can end before its chain meets the next block.</summary>
    private static double LatestEnd(ActorSchedule s, int action, bool cut)
    {
        var last = ChainEnd(s, action);
        if (last + 1 == s.Blocks.Count)
            return double.PositiveInfinity;
        // What's joined after it goes along, at least as far as the last one's own end.
        var along = last == action ? 0.0 : LeastEnd(s, last, cut) - s.Blocks[action].End;
        return s.Blocks[last + 1].Start - along;
    }

    /// <summary>The start of an action put after <paramref name="action"/>, or null when it's joined.</summary>
    private static double? StartAfter(ActorSchedule s, int action)
    {
        if (!IsOpen(s.Actor.Actions[action]))
            return null;
        var end = s.Blocks[action].End;
        return double.IsPositiveInfinity(end) ? s.RunEnd(action, 0.0) : end;
    }

    /// <summary><paramref name="actor"/> with the action after the open emote <paramref name="action"/> starting at <paramref name="drawn"/>, or when the emote's first run ends if that's later.</summary>
    private static Actor WithRoomForARun(ActorSchedule s, Actor actor, int action, double drawn)
    {
        var next = WithStart(actor, action + 1, drawn);
        return WithStart(next, action + 1, Math.Max(drawn, s.With(next).RunEnd(action, 0.0)));
    }

    /// <summary><paramref name="actor"/>, whose actions <paramref name="were"/> at those indexes, with what's after each open emote late enough for its first run, or for as long as it lasted when that's shorter.</summary>
    private static Actor WithOpenEmotesKept(ActorSchedule s, Actor actor, List<int> were)
    {
        for (var i = 0; i + 1 < actor.Actions.Count; i++)
        {
            if (!IsOpen(actor.Actions[i]))
                continue;
            var laid = s.With(actor);
            var (block, was) = (laid.Blocks[i], s.Blocks[were[i]]);
            var keeps = Math.Min(laid.RunEnd(i, 0.0), block.Acts + (was.End - was.Acts));
            if (block.End < keeps - TimelineLength.SameSeconds)
                actor = WithStart(actor, i + 1, keeps);
        }

        return actor;
    }

    /// <summary><paramref name="start"/>, or the end of the nearest run of an open emote before it when that's within <paramref name="snap"/>.</summary>
    private static double Snapped(ActorSchedule s, int action, double start, double snap)
    {
        if (
            snap <= 0.0
            || action == 0
            || !IsOpen(s.Actor.Actions[action - 1])
            || s.Actor.Actions[action - 1] is not EmoteAction
        )
            return start;
        var run = s.RunOf(action - 1);
        var acts = s.Blocks[action - 1].Acts;
        var count = Math.Round(run.CountAt(start - acts), MidpointRounding.AwayFromZero);
        var end = acts + run.EndOf(Math.Max(count, MinTimes));
        return Math.Abs(end - start) <= snap ? end : start;
    }

    /// <summary><paramref name="actor"/> with the action after <paramref name="action"/>'s chain joined if it touches, and any other that touches the one before it and didn't in <paramref name="s"/>, where they <paramref name="were"/> at those indexes if elsewhere.</summary>
    private static Actor JoinedWhereTouching(ActorSchedule s, Actor actor, int action, List<int>? were = null)
    {
        var laid = s.With(actor);
        var edited = ChainEnd(laid, action);
        for (var i = 0; i + 1 < laid.Blocks.Count; i++)
        {
            if (actor.Actions[i + 1].Start is null || !Touches(laid, i))
                continue;
            var (first, second) = were is null ? (i, i + 1) : (were[i], were[i + 1]);
            if (i == edited || second != first + 1 || !Touches(s, first))
                actor = WithStart(actor, i + 1, null);
        }

        return actor;
    }

    /// <summary>True when the action after one begins as it ends; never after an open emote, whose end it decides.</summary>
    private static bool Touches(ActorSchedule s, int action) =>
        !IsOpen(s.Actor.Actions[action]) && Same(s.Blocks[action + 1].Start, s.Blocks[action].End);

    /// <summary>The runs that end nearest <paramref name="wanted"/> seconds and within <paramref name="room"/>, or null when not even one does.</summary>
    private static EmoteLength.Times? NearestRuns(EmoteRun run, double wanted, double room)
    {
        var nearest = Math.Round(run.CountAt(wanted), MidpointRounding.AwayFromZero);
        var fits = Math.Floor(run.CountAt(room + TimelineLength.SameSeconds));
        var count = Math.Min(Math.Clamp(nearest, MinTimes, MaxTimes), fits);
        return count >= MinTimes ? new EmoteLength.Times((int)count) : null;
    }

    /// <summary>The seconds nearest <paramref name="wanted"/> within the limits and <paramref name="room"/>, or null when there's less room than the least.</summary>
    private static EmoteLength.Seconds? NearestSeconds(double wanted, double room)
    {
        if (room < MinSeconds)
            return null;
        return new EmoteLength.Seconds(Math.Clamp(wanted, MinSeconds, Math.Min(room, MaxSeconds)));
    }

    private static bool SameLength(EmoteLength a, EmoteLength b) =>
        a is EmoteLength.Seconds x && b is EmoteLength.Seconds y ? Same(x.Value, y.Value) : a == b;

    /// <summary>The actor with an action replaced by <paramref name="changed"/> held to the limits, or the same one when that changes nothing.</summary>
    private static Actor Changed(ActorSchedule s, int action, ActorAction changed)
    {
        var current = s.Actor.Actions[action];
        return changed == current || Held(changed) is not { } held || held == current
            ? s.Actor
            : With(s.Actor, action, held);
    }

    /// <summary><paramref name="action"/> held to the limits, or null when it has a number that isn't finite.</summary>
    private static ActorAction? Held(ActorAction action)
    {
        if (!IsFinite(action.Rotation) || !IsFinite(action.TurnSpeed))
            return null;
        var held = action with
        {
            Rotation = action.Rotation is { } rotation ? Turning.Wrap(rotation) : null,
            TurnSpeed = Held(action.TurnSpeed, MinTurnSpeed, MaxTurnSpeed),
        };
        return held switch
        {
            MoveAction move when InReach(move.Mark) && IsFinite(move.Speed) && IsFinite(move.SetOffSpeed) => move with
            {
                Speed = Held(move.Speed, MinSpeed, MaxSpeed),
                SetOffSpeed = Held(move.SetOffSpeed, MinTurnSpeed, MaxTurnSpeed),
            },
            EmoteAction emote when Held(emote.Length) is { } length && double.IsFinite(emote.Skip) => emote with
            {
                Length = length,
                Skip = Math.Clamp(emote.Skip, 0.0, MaxSeconds),
            },
            _ => null,
        };
    }

    private static EmoteLength? Held(EmoteLength length) =>
        length switch
        {
            EmoteLength.Times times => new EmoteLength.Times(Math.Clamp(times.Count, MinTimes, MaxTimes)),
            EmoteLength.Seconds seconds => double.IsFinite(seconds.Value)
                ? new EmoteLength.Seconds(Math.Clamp(seconds.Value, MinSeconds, MaxSeconds))
                : null,
            _ => length,
        };

    private static float? Held(float? value, float min, float max) =>
        value is { } given ? Math.Clamp(given, min, max) : null;

    private static bool IsFinite(float? value) => value is not { } given || float.IsFinite(given);
}
