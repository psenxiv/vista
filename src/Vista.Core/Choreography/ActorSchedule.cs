using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Choreography;

/// <summary>An actor's actions laid out in time, and where the actor is at any of it.</summary>
public sealed class ActorSchedule
{
    /// <summary>How fast an actor turns on the spot, in radians a second, unless given: 135° a second.</summary>
    public const float TurnSpeed = 0.75f * MathF.PI;

    /// <summary>How fast an actor turns to face the way they go as they set off, in radians a second, unless given: 270° a second.</summary>
    public const float SetOffSpeed = 1.5f * MathF.PI;

    /// <summary>The shortest a run of an emote counts as, in seconds.</summary>
    private const double MinRun = 0.1;

    private readonly Func<uint, EmoteRun> runs;
    private readonly GaitSpeeds speeds;
    private readonly float turnSpeed;
    private readonly IReadOnlyList<Stretch> stretches;

    /// <summary>Lays out <paramref name="actor"/>'s actions, with how long their emotes take from <paramref name="runs"/>; refuses an action joined to an open emote.</summary>
    public ActorSchedule(Actor actor, Func<uint, EmoteRun> runs, GaitSpeeds? speeds = null, float turnSpeed = TurnSpeed)
    {
        Actor = actor;
        this.runs = runs;
        this.speeds = speeds ?? GaitSpeeds.Default;
        this.turnSpeed = turnSpeed;
        var layout = new Layout(actor.Position, actor.Rotation, !actor.Floats);
        var blocks = new List<ActionSpan>();
        for (var i = 0; i < actor.Actions.Count; i++)
        {
            var start = StartOf(actor.Actions[i], layout.Time);
            var turnsAt = actor.Actions[i].TurnSpeed ?? turnSpeed;
            var acts = start;
            layout.Stand(start);
            if (actor.Actions[i] is EmoteAction emote)
            {
                layout.Turn(i, emote.Rotation, turnsAt);
                acts = layout.Time;
                var next = i + 1 < actor.Actions.Count ? actor.Actions[i + 1] : null;
                var until = EndOf(emote, layout.Time, next);
                Endless = double.IsPositiveInfinity(until);
                End = Endless ? layout.Time + RunOf(emote).EndOf(ActionEditing.MinTimes) : until;
                layout.Emote(i, emote, until, SkipOf(emote));
            }
            else
            {
                var move = (MoveAction)actor.Actions[i];
                layout.Move(i, move, this.speeds.Of(move.Gait));
                layout.Turn(i, move.Rotation, turnsAt);
                End = layout.Time;
            }

            blocks.Add(new ActionSpan(i, start, layout.Time, acts));
        }

        layout.Stand(double.PositiveInfinity);
        Blocks = blocks;
        stretches = layout.Stretches;
    }

    /// <summary>The actor laid out.</summary>
    public Actor Actor { get; }

    /// <summary>One block per action, in their order.</summary>
    public IReadOnlyList<ActionSpan> Blocks { get; }

    /// <summary>The latest end of any block that has one, in seconds; an endless emote counts as its turn and first run.</summary>
    public double End { get; }

    /// <summary>True when the last action is an open emote.</summary>
    public bool Endless { get; }

    /// <summary>The actor at <paramref name="time"/>; below 0 is 0, and where one action ends and another begins, the later one counts.</summary>
    public ActorMoment At(double time)
    {
        var t = Math.Max(time, 0.0);
        var index = stretches.Count - 1;
        while (index > 0 && stretches[index].Start > t)
            index--;
        return stretches[index].At(t);
    }

    /// <summary>Another actor laid out with the same runs and speeds.</summary>
    public ActorSchedule With(Actor actor) => new(actor, runs, speeds, turnSpeed);

    /// <summary>The same actor laid out with other lengths for their emotes' runs, and the same speeds.</summary>
    internal ActorSchedule With(Func<uint, EmoteRun> runs) => new(Actor, runs, speeds, turnSpeed);

    /// <summary>How long <paramref name="emote"/> takes the actor, its opening shorter by what it skips; a run under the shortest a run counts as or not finite counts as that; the opening is below 0 when the skip goes past it.</summary>
    public EmoteRun RunOf(EmoteAction emote)
    {
        var full = FullRunOf(emote);
        return full with { Opening = full.Opening - SkipOf(emote) };
    }

    /// <summary>How far into <paramref name="emote"/> it begins: what it skips, leaving at least the shortest a run counts as of its first run.</summary>
    public double SkipOf(EmoteAction emote)
    {
        var full = FullRunOf(emote);
        var most = Math.Max(full.Opening + full.Seconds - MinRun, 0.0);
        return double.IsFinite(emote.Skip) ? Math.Clamp(emote.Skip, 0.0, most) : 0.0;
    }

    private EmoteRun FullRunOf(EmoteAction emote)
    {
        var (opening, seconds) = runs(emote.Emote);
        return new EmoteRun(
            double.IsFinite(opening) ? Math.Max(opening, 0.0) : 0.0,
            double.IsFinite(seconds) ? Math.Max(seconds, MinRun) : MinRun
        );
    }

    /// <summary>The actor with an action's turn done: as an emote begins, or as a move ends.</summary>
    public ActorMoment Turned(int action) =>
        At(Actor.Actions[action] is EmoteAction ? Blocks[action].Acts : Blocks[action].End);

    /// <summary>When the run of an emote that <paramref name="time"/> is in ends, or its first run before that.</summary>
    public double RunEnd(int action, double time)
    {
        var run = RunOf((EmoteAction)Actor.Actions[action]);
        var acts = Blocks[action].Acts;
        var count = Math.Ceiling(run.CountAt(time - acts - TimelineLength.SameSeconds));
        return acts + run.EndOf(Math.Max(count, ActionEditing.MinTimes));
    }

    /// <summary>When an action starts, with the one before it ending at <paramref name="earliest"/>.</summary>
    private static double StartOf(ActorAction action, double earliest) =>
        action.Start is { } start && start - earliest >= TimelineLength.SameSeconds ? start : earliest;

    /// <summary>When <paramref name="emote"/> ends, its turn done at <paramref name="turned"/> and <paramref name="next"/> the action after it.</summary>
    private double EndOf(EmoteAction emote, double turned, ActorAction? next)
    {
        if (emote.Length is EmoteLength.Times { Count: var count })
            return turned + RunOf(emote).EndOf(count);
        if (emote.Length is EmoteLength.Seconds { Value: var seconds })
            return turned + seconds;
        if (next is null)
            return double.PositiveInfinity;
        if (next.Start is null)
            throw new ArgumentException("An action can't be joined to an open emote");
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
        /// <summary>How far into the animation the actor is at <paramref name="time"/>.</summary>
        public double Into(double time) => First.Into + ((time - Start) * First.Pace);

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
                Into = Into(time),
            };
        }
    }

    /// <summary>The stretches laid end to end so far, and how they leave the actor.</summary>
    private sealed class Layout(Vector3 position, float rotation, bool grounded)
    {
        private readonly List<Stretch> stretches = [];
        private Vector3 position = position;
        private float rotation = rotation;
        private bool grounded = grounded;

        /// <summary>When the last stretch ends.</summary>
        public double Time { get; private set; }

        /// <summary>The stretches, in time order.</summary>
        public IReadOnlyList<Stretch> Stretches => stretches;

        /// <summary>Stands still, between actions, until <paramref name="until"/>.</summary>
        public void Stand(double until) => Add(Activity.Standing, null, null, until);

        /// <summary>Turns to <paramref name="to"/> on the spot at <paramref name="speed"/>, unless it's null or the actor already has it.</summary>
        public void Turn(int action, float? to, float speed)
        {
            var sweep = to is { } target ? Turning.Sweep(rotation, target) : 0f;
            if (sweep == 0f)
                return;
            var seconds = (double)MathF.Abs(sweep) / speed;
            var activity = sweep > 0f ? Activity.TurningLeft : Activity.TurningRight;
            Add(activity, action, null, Time + seconds, position, 0.0, sweep, seconds, 1f);
        }

        /// <summary>Emotes on the spot until <paramref name="until"/>, from <paramref name="skip"/> seconds into the emote.</summary>
        public void Emote(int action, EmoteAction emote, double until, double skip)
        {
            if (until > Time)
                Add(Activity.Emoting, action, emote, until, position, 0.0, 0f, 0.0, 1f, skip);
        }

        /// <summary>Goes to a move's mark at its own speed or <paramref name="usual"/>, its gait's, turning to face it while setting off at its own set-off speed or the usual one; with no distance, goes there at once.</summary>
        public void Move(int action, MoveAction move, float usual)
        {
            var speed = move.Speed ?? usual;
            var offset = move.Mark - position;
            var seconds = (double)CameraRotation.Sideways(offset) / speed;
            if (seconds < TimelineLength.SameSeconds)
            {
                (position, grounded) = (move.Mark, !move.Floats);
                return;
            }

            var facing = Vectors.SignedAngle(Vector3.UnitZ, offset with { Y = 0f }, Vector3.UnitY);
            var sweep = Turning.Sweep(rotation, facing);
            Add(
                move.Gait == Gait.Run ? Activity.Running : Activity.Walking,
                action,
                null,
                Time + seconds,
                move.Mark,
                seconds,
                sweep,
                Math.Min(MathF.Abs(sweep) / (move.SetOffSpeed ?? SetOffSpeed), seconds),
                speed / usual,
                arrivesGrounded: !move.Floats
            );
        }

        /// <summary>Adds a stretch that stays where the actor is, unless it has no length.</summary>
        private void Add(Activity activity, int? action, EmoteAction? emote, double until)
        {
            if (until > Time)
                Add(activity, action, emote, until, position, 0.0, 0f, 0.0, 1f);
        }

        /// <summary>Adds a stretch, whose animation carries on from the one before unless that's another or either is an emote, when it starts <paramref name="from"/> seconds in.</summary>
        private void Add(
            Activity activity,
            int? action,
            EmoteAction? emote,
            double until,
            Vector3 to,
            double travelSeconds,
            float sweep,
            double turnSeconds,
            float pace,
            double from = 0.0,
            bool? arrivesGrounded = null
        )
        {
            var carriesOn =
                activity != Activity.Emoting && stretches.Count > 0 && stretches[^1].First.Activity == activity;
            var began = carriesOn ? stretches[^1].First.Began : Time;
            var into = carriesOn ? stretches[^1].Into(Time) : from;

            // A walk keeps to the ground only between places that are both on it.
            var onGround = grounded && (arrivesGrounded ?? true);
            var first = new ActorMoment(position, rotation, activity, emote, began, action, into, pace, onGround);
            stretches.Add(new Stretch(Time, first, to, travelSeconds, sweep, turnSeconds));
            Time = until;
            position = to;
            grounded = arrivesGrounded ?? grounded;
            rotation = Turning.Wrap(rotation + sweep);
        }
    }
}
