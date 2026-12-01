using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Blocking;

/// <summary>An actor's orders laid out in time, and where the actor is at any of it.</summary>
public sealed class ActorSchedule
{
    /// <summary>How fast an actor turns on the spot, in radians a second, unless given.</summary>
    public const float TurnSpeed = MathF.PI;

    /// <summary>How long turning to set off takes, in seconds, done while moving.</summary>
    private const double SetOffSeconds = 0.25;

    private readonly IReadOnlyList<Stretch> stretches;

    /// <summary>Lays out <paramref name="actor"/>'s orders, with how long their emotes take from <paramref name="runs"/>; refuses an order joined to an open emote.</summary>
    public ActorSchedule(Actor actor, GaitSpeeds speeds, Func<uint, EmoteRun> runs, float turnSpeed = TurnSpeed)
    {
        var layout = new Layout(actor.Position, actor.Rotation, turnSpeed);
        var blocks = new List<OrderBlock>();
        for (var i = 0; i < actor.Orders.Count; i++)
        {
            var start = StartOf(actor.Orders[i], layout.Time);
            layout.Stand(start);
            if (actor.Orders[i] is EmoteOrder emote)
            {
                layout.Turn(i, emote.Rotation);
                var next = i + 1 < actor.Orders.Count ? actor.Orders[i + 1] : null;
                var until = EndOf(emote, layout.Time, runs, next);
                Endless = double.IsPositiveInfinity(until);
                End = Endless ? layout.Time : until;
                layout.Emote(i, emote, until);
            }
            else
            {
                var move = (MoveOrder)actor.Orders[i];
                layout.Move(i, move, move.Gait == Gait.Run ? speeds.Run : speeds.Walk);
                layout.Turn(i, move.Rotation);
                End = layout.Time;
            }

            blocks.Add(new OrderBlock(i, start, layout.Time));
        }

        layout.Stand(double.PositiveInfinity);
        Blocks = blocks;
        stretches = layout.Stretches;
    }

    /// <summary>One block per order, in their order.</summary>
    public IReadOnlyList<OrderBlock> Blocks { get; }

    /// <summary>The latest end of any block that has one, in seconds; an endless emote counts as its start and turn.</summary>
    public double End { get; }

    /// <summary>True when the last order is an open emote.</summary>
    public bool Endless { get; }

    /// <summary>The actor at <paramref name="time"/>; below 0 is 0, and where one order ends and another begins, the later one counts.</summary>
    public ActorMoment At(double time)
    {
        var t = Math.Max(time, 0.0);
        var index = stretches.Count - 1;
        while (index > 0 && stretches[index].Start > t)
            index--;
        return stretches[index].At(t);
    }

    /// <summary>When an order starts, with the one before it ending at <paramref name="earliest"/>.</summary>
    private static double StartOf(Order order, double earliest) =>
        order.Start is { } start && start - earliest >= BlockingTimeline.SameSeconds ? start : earliest;

    /// <summary>When <paramref name="emote"/> ends, its turn done at <paramref name="turned"/> and <paramref name="next"/> the order after it.</summary>
    private static double EndOf(EmoteOrder emote, double turned, Func<uint, EmoteRun> runs, Order? next)
    {
        if (emote.Length is EmoteLength.Times { Count: var count })
            return turned + runs(emote.Emote).EndOf(count);
        if (emote.Length is EmoteLength.Seconds { Value: var seconds })
            return turned + seconds;
        if (next is null)
            return double.PositiveInfinity;
        if (next.Start is null)
            throw new ArgumentException("An order can't be joined to an open emote");
        return StartOf(next, turned);
    }

    /// <summary>A stretch of time with one activity: the moment it starts with, and where the actor moves and how far they turn from there.</summary>
    private sealed record Stretch(
        double Start,
        ActorMoment First,
        Vector3 To,
        double TravelSeconds,
        float Sweep,
        double TurnSeconds
    )
    {
        /// <summary>The actor at <paramref name="time"/>, in this stretch.</summary>
        public ActorMoment At(double time)
        {
            var into = (float)(time - Start);
            var moved = Fraction.Between(into, 0f, (float)TravelSeconds, 1f);
            var turned = Hermite.Smoothstep(Fraction.Between(into, 0f, (float)TurnSeconds, 1f));
            return First with
            {
                Position = Vector3.Lerp(First.Position, To, moved),
                Rotation = Turning.Wrap(First.Rotation + (Sweep * turned)),
            };
        }
    }

    /// <summary>The stretches laid end to end so far, and how they leave the actor.</summary>
    private sealed class Layout(Vector3 position, float rotation, float turnSpeed)
    {
        private readonly List<Stretch> stretches = [];
        private Vector3 position = position;
        private float rotation = rotation;

        /// <summary>When the last stretch ends.</summary>
        public double Time { get; private set; }

        /// <summary>The stretches, in time order.</summary>
        public IReadOnlyList<Stretch> Stretches => stretches;

        /// <summary>Stands still, between orders, until <paramref name="until"/>.</summary>
        public void Stand(double until) => Add(Activity.Standing, null, null, until);

        /// <summary>Turns to <paramref name="to"/> on the spot, unless it's null or the actor already has it.</summary>
        public void Turn(int order, float? to)
        {
            var sweep = to is { } target ? Turning.Sweep(rotation, target) : 0f;
            if (sweep == 0f)
                return;
            var seconds = (double)MathF.Abs(sweep) / turnSpeed;
            var activity = sweep > 0f ? Activity.TurningLeft : Activity.TurningRight;
            Add(activity, order, null, Time + seconds, position, 0.0, sweep, seconds);
        }

        /// <summary>Emotes on the spot until <paramref name="until"/>.</summary>
        public void Emote(int order, EmoteOrder emote, double until) => Add(Activity.Emoting, order, emote, until);

        /// <summary>Goes to a move's mark, turning to face it while setting off; with no distance, goes there at once.</summary>
        public void Move(int order, MoveOrder move, float speed)
        {
            var offset = move.Mark - position;
            var seconds = (double)CameraRotation.Sideways(offset) / speed;
            if (seconds < BlockingTimeline.SameSeconds)
            {
                position = move.Mark;
                return;
            }

            var facing = Vectors.SignedAngle(Vector3.UnitZ, offset with { Y = 0f }, Vector3.UnitY);
            Add(
                move.Gait == Gait.Run ? Activity.Running : Activity.Walking,
                order,
                null,
                Time + seconds,
                move.Mark,
                seconds,
                Turning.Sweep(rotation, facing),
                Math.Min(SetOffSeconds, seconds)
            );
        }

        /// <summary>Adds a stretch that stays where the actor is, unless it has no length.</summary>
        private void Add(Activity activity, int? order, EmoteOrder? emote, double until)
        {
            if (until > Time)
                Add(activity, order, emote, until, position, 0.0, 0f, 0.0);
        }

        /// <summary>Adds a stretch, whose animation carries on from the one before unless that's another or either is an emote.</summary>
        private void Add(
            Activity activity,
            int? order,
            EmoteOrder? emote,
            double until,
            Vector3 to,
            double travelSeconds,
            float sweep,
            double turnSeconds
        )
        {
            var carriesOn =
                activity != Activity.Emoting && stretches.Count > 0 && stretches[^1].First.Activity == activity;
            var began = carriesOn ? stretches[^1].First.Began : Time;
            var first = new ActorMoment(position, rotation, activity, emote, began, order);
            stretches.Add(new Stretch(Time, first, to, travelSeconds, sweep, turnSeconds));
            Time = until;
            position = to;
            rotation = Turning.Wrap(rotation + sweep);
        }
    }
}
