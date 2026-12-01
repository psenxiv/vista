using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Editing;

namespace Vista.Core.Blocking;

/// <summary>Edits of an actor's orders: each works from where the schedule draws them and gives a new actor, or the same one when nothing changes, as it doesn't for a number that isn't finite.</summary>
public static class OrderEditing
{
    /// <summary>The most runs an emote can be given.</summary>
    public const int MaxTimes = 99;

    /// <summary>The least and most seconds an emote can be given.</summary>
    public const double MinSeconds = 0.1;
    public const double MaxSeconds = 600.0;

    /// <summary>The least and most a move's own speed can be, in yalms a second.</summary>
    public const float MinSpeed = 0.1f;
    public const float MaxSpeed = 20f;

    /// <summary>The least and most an order's own turn speed can be, in radians a second.</summary>
    public const float MinTurnSpeed = 10f * Angles.Degree;
    public const float MaxTurnSpeed = 1440f * Angles.Degree;

    /// <summary>Adds <paramref name="order"/>, whatever its own start: after the chain <paramref name="playhead"/> is in, or at the playhead in a gap; with the index it has, or −1 when nothing is added.</summary>
    public static (Actor Actor, int Order) Add(ActorSchedule s, Order order, double playhead)
    {
        if (!double.IsFinite(playhead) || Held(order) is not { } added)
            return (s.Actor, -1);
        var (index, start) = PlaceAt(s, Math.Max(playhead, 0.0));
        var orders = ListEdit.Insert(s.Actor.Orders, index, added with { Start = start });
        var actor = s.Actor with { Orders = orders };
        if (IsOpen(added) && index < s.Blocks.Count)
            actor = WithRoomForARun(s, actor, index, s.Blocks[index].Start);
        return (actor, index);
    }

    /// <summary>Moves a block by <paramref name="by"/> seconds from where it's drawn, with its chain, or with everything after it for <paramref name="rest"/>; within <paramref name="snap"/> seconds of where a run of an open emote before it ends, it goes there.</summary>
    public static Actor Drag(ActorSchedule s, int order, double by, bool rest, double snap)
    {
        if (!double.IsFinite(by) || !double.IsFinite(snap) || by == 0.0)
            return s.Actor;
        var drawn = s.Blocks[order].Start;
        var earliest = order == 0 ? 0.0 : LeastEnd(s, order - 1);
        var latest = rest ? double.PositiveInfinity : drawn + RoomAfter(s, order);
        var start = Math.Clamp(Snapped(s, order, drawn + by, snap), earliest, latest);
        if (Same(start, drawn))
            return s.Actor;

        var orders = s.Actor.Orders.ToArray();
        var joins = order > 0 && !IsOpen(orders[order - 1]) && Same(start, earliest);
        orders[order] = orders[order] with { Start = joins ? null : start };
        for (var i = order + 1; rest && i < orders.Length; i++)
            if (orders[i].Start is not null)
                orders[i] = orders[i] with { Start = s.Blocks[i].Start + (start - drawn) };
        return JoinedWhereTouching(s, s.Actor with { Orders = orders }, order);
    }

    /// <summary>Moves an emote's right edge to <paramref name="end"/>, as near as there's room: to the end of the nearest run for <paramref name="whole"/>, or anywhere.</summary>
    public static Actor Resize(ActorSchedule s, int order, double end, bool whole)
    {
        if (s.Actor.Orders[order] is not EmoteOrder emote || !double.IsFinite(end) || Same(end, s.Blocks[order].End))
            return s.Actor;
        var wanted = end - s.Blocks[order].Acts;
        var room = LatestEnd(s, order) - s.Blocks[order].Acts;
        EmoteLength? length = whole ? NearestRuns(s.RunOf(emote), wanted, room) : NearestSeconds(wanted, room);
        if (length is null || SameLength(length, emote.Length))
            return s.Actor;
        return JoinedWhereTouching(s, With(s.Actor, order, emote with { Length = length }), order);
    }

    /// <summary>Takes an order away. The next keeps how it starts, except that one joined as the first, or left after an open emote, starts where it was drawn.</summary>
    public static Actor Delete(ActorSchedule s, int order)
    {
        var orders = s.Actor.Orders.ToList();
        orders.RemoveAt(order);
        var actor = s.Actor with { Orders = orders };
        if (order == orders.Count)
            return actor;
        var keeps = order == 0 ? orders[order].Start is not null : !IsOpen(orders[order - 1]);
        return keeps ? actor : WithStart(actor, order, s.Blocks[order + 1].Start);
    }

    /// <summary>Moves a move's mark.</summary>
    public static Actor SetMark(ActorSchedule s, int order, Vector3 mark) =>
        s.Actor.Orders[order] is MoveOrder move ? Changed(s, order, move with { Mark = mark }) : s.Actor;

    /// <summary>Makes a move a walk or a run, at that gait's speed when it was the other.</summary>
    public static Actor SetGait(ActorSchedule s, int order, Gait gait) =>
        s.Actor.Orders[order] is MoveOrder move && move.Gait != gait
            ? Changed(s, order, move with { Gait = gait, Speed = null })
            : s.Actor;

    /// <summary>Gives a move its own speed, held to the limits, or null for its gait's.</summary>
    public static Actor SetSpeed(ActorSchedule s, int order, float? speed) =>
        s.Actor.Orders[order] is MoveOrder move ? Changed(s, order, move with { Speed = speed }) : s.Actor;

    /// <summary>Gives an order its own turn speed, held to the limits, or null for the usual one.</summary>
    public static Actor SetTurnSpeed(ActorSchedule s, int order, float? speed) =>
        Changed(s, order, s.Actor.Orders[order] with { TurnSpeed = speed });

    /// <summary>Gives an order a rotation to turn to, wrapped, or null for none.</summary>
    public static Actor SetRotation(ActorSchedule s, int order, float? rotation) =>
        Changed(s, order, s.Actor.Orders[order] with { Rotation = rotation });

    /// <summary>Gives an emote a length, held to the limits; after one made open the next order has its own start, where it's drawn.</summary>
    public static Actor SetLength(ActorSchedule s, int order, EmoteLength length)
    {
        if (s.Actor.Orders[order] is not EmoteOrder emote)
            return s.Actor;
        var actor = Changed(s, order, emote with { Length = length });
        var opened = !ReferenceEquals(actor, s.Actor) && length is EmoteLength.Open;
        return opened && order + 1 < s.Blocks.Count ? WithStart(actor, order + 1, s.Blocks[order + 1].Start) : actor;
    }

    /// <summary>Moves where the actor starts, with the rotation wrapped.</summary>
    public static Actor MoveStart(ActorSchedule s, Vector3 position, float rotation)
    {
        if (!Vectors.IsFinite(position) || !float.IsFinite(rotation))
            return s.Actor;
        var moved = s.Actor with { Position = position, Rotation = Turning.Wrap(rotation) };
        return moved == s.Actor ? s.Actor : moved;
    }

    /// <summary>The length an emote is added with: open for one the game loops, or one run.</summary>
    public static EmoteLength StartingLength(bool gameLoops) =>
        gameLoops ? new EmoteLength.Open() : new EmoteLength.Times(1);

    /// <summary>True when every number of <paramref name="order"/> is finite and within the limits, its rotation wrapped or not.</summary>
    internal static bool InLimits(Order order) =>
        order.Start is not (< 0.0 or double.NaN or double.PositiveInfinity)
        && Held(order) is { } held
        && held with { Rotation = order.Rotation } == order;

    /// <summary>True when the first order has a start of its own, and so has each after an open emote.</summary>
    internal static bool StartsAllowed(IReadOnlyList<Order> orders)
    {
        for (var i = 0; i < orders.Count; i++)
            if (orders[i].Start is null && (i == 0 || IsOpen(orders[i - 1])))
                return false;
        return true;
    }

    private static bool IsOpen(Order order) => order is EmoteOrder { Length: EmoteLength.Open };

    private static bool Same(double a, double b) => Math.Abs(a - b) < BlockingTimeline.SameSeconds;

    private static Actor With(Actor actor, int order, Order changed) =>
        actor with
        {
            Orders = ListEdit.Replace(actor.Orders, order, changed),
        };

    private static Actor WithStart(Actor actor, int order, double? start) =>
        With(actor, order, actor.Orders[order] with { Start = start });

    /// <summary>The last order of the chain <paramref name="order"/> is in.</summary>
    private static int ChainEnd(ActorSchedule s, int order)
    {
        var orders = s.Actor.Orders;
        while (order + 1 < orders.Count && orders[order + 1].Start is null)
            order++;
        return order;
    }

    /// <summary>The soonest an order can end: an open emote as its turn is done.</summary>
    private static double LeastEnd(ActorSchedule s, int order) =>
        IsOpen(s.Actor.Orders[order]) ? s.Blocks[order].Acts : s.Blocks[order].End;

    /// <summary>How far right the chain from <paramref name="order"/> can move before it meets the next block.</summary>
    private static double RoomAfter(ActorSchedule s, int order)
    {
        var last = ChainEnd(s, order);
        return last + 1 < s.Blocks.Count ? s.Blocks[last + 1].Start - LeastEnd(s, last) : double.PositiveInfinity;
    }

    /// <summary>The latest an emote can end before its chain meets the next block.</summary>
    private static double LatestEnd(ActorSchedule s, int order)
    {
        var last = ChainEnd(s, order);
        if (last + 1 == s.Blocks.Count)
            return double.PositiveInfinity;
        // What's joined after it goes along, at least as far as the last one's own end.
        var along = last == order ? 0.0 : LeastEnd(s, last) - s.Blocks[order].End;
        return s.Blocks[last + 1].Start - along;
    }

    /// <summary>Where an order added at <paramref name="playhead"/> goes, and its start, or null when it's joined.</summary>
    private static (int Index, double? Start) PlaceAt(ActorSchedule s, double playhead)
    {
        for (var i = s.Blocks.Count - 1; i >= 0; i--)
        {
            var block = s.Blocks[i];
            if (playhead <= block.Start - BlockingTimeline.SameSeconds)
                continue;
            if (playhead >= block.End + BlockingTimeline.SameSeconds)
                break;
            var last = ChainEnd(s, i);
            return (last + 1, IsOpen(s.Actor.Orders[last]) ? s.RunEnd(last, playhead) : null);
        }

        var next = ListEdit.IndexOf(s.Blocks, b => b.Start > playhead);
        return (next < 0 ? s.Blocks.Count : next, playhead);
    }

    /// <summary><paramref name="actor"/> with the order after the open emote <paramref name="order"/> starting at <paramref name="drawn"/>, or when the emote's first run ends if that's later.</summary>
    private static Actor WithRoomForARun(ActorSchedule s, Actor actor, int order, double drawn)
    {
        var next = WithStart(actor, order + 1, drawn);
        return WithStart(next, order + 1, Math.Max(drawn, s.With(next).RunEnd(order, 0.0)));
    }

    /// <summary><paramref name="start"/>, or the end of the nearest run of an open emote before it when that's within <paramref name="snap"/>.</summary>
    private static double Snapped(ActorSchedule s, int order, double start, double snap)
    {
        if (snap <= 0.0 || order == 0 || s.Actor.Orders[order - 1] is not EmoteOrder { Length: EmoteLength.Open } emote)
            return start;
        var run = s.RunOf(emote);
        var acts = s.Blocks[order - 1].Acts;
        var end = acts + run.EndOf(Math.Max(Math.Round((start - acts - run.Opening) / run.Seconds), 1.0));
        return Math.Abs(end - start) <= snap ? end : start;
    }

    /// <summary><paramref name="actor"/>, whose chain from <paramref name="order"/> was moved or made longer or shorter, with the order after that joined if it touches and may be.</summary>
    private static Actor JoinedWhereTouching(ActorSchedule s, Actor actor, int order)
    {
        var last = ChainEnd(s, order);
        if (last + 1 >= actor.Orders.Count || IsOpen(actor.Orders[last]))
            return actor;
        var blocks = s.With(actor).Blocks;
        return Same(blocks[last + 1].Start, blocks[last].End) ? WithStart(actor, last + 1, null) : actor;
    }

    /// <summary>The runs that end nearest <paramref name="wanted"/> seconds and within <paramref name="room"/>, or null when not even one does.</summary>
    private static EmoteLength.Times? NearestRuns(EmoteRun run, double wanted, double room)
    {
        var nearest = Math.Round((wanted - run.Opening) / run.Seconds, MidpointRounding.AwayFromZero);
        var fits = Math.Floor((room - run.Opening + BlockingTimeline.SameSeconds) / run.Seconds);
        var count = Math.Min(Math.Clamp(nearest, 1.0, MaxTimes), fits);
        return count >= 1.0 ? new EmoteLength.Times((int)count) : null;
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

    /// <summary>The actor with an order replaced by <paramref name="changed"/> held to the limits, or the same one when that changes nothing.</summary>
    private static Actor Changed(ActorSchedule s, int order, Order changed)
    {
        var current = s.Actor.Orders[order];
        return changed == current || Held(changed) is not { } held || held == current
            ? s.Actor
            : With(s.Actor, order, held);
    }

    /// <summary><paramref name="order"/> held to the limits, or null when it has a number that isn't finite.</summary>
    private static Order? Held(Order order)
    {
        if (!IsFinite(order.Rotation) || !IsFinite(order.TurnSpeed))
            return null;
        var held = order with
        {
            Rotation = order.Rotation is { } rotation ? Turning.Wrap(rotation) : null,
            TurnSpeed = Held(order.TurnSpeed, MinTurnSpeed, MaxTurnSpeed),
        };
        return held switch
        {
            MoveOrder move when Vectors.IsFinite(move.Mark) && IsFinite(move.Speed) => move with
            {
                Speed = Held(move.Speed, MinSpeed, MaxSpeed),
            },
            EmoteOrder emote when Held(emote.Length) is { } length => emote with { Length = length },
            _ => null,
        };
    }

    private static EmoteLength? Held(EmoteLength length) =>
        length switch
        {
            EmoteLength.Times times => new EmoteLength.Times(Math.Clamp(times.Count, 1, MaxTimes)),
            EmoteLength.Seconds seconds => double.IsFinite(seconds.Value)
                ? new EmoteLength.Seconds(Math.Clamp(seconds.Value, MinSeconds, MaxSeconds))
                : null,
            _ => length,
        };

    private static float? Held(float? value, float min, float max) =>
        value is { } given ? Math.Clamp(given, min, max) : null;

    private static bool IsFinite(float? value) => value is not { } given || float.IsFinite(given);
}
