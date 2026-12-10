using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Choreography;

/// <summary>An actor's actions laid out in time, and where the actor is at any of it.</summary>
public sealed class ActorSchedule
{
    /// <summary>How fast an actor turns on the spot, in radians a second, unless the action gives its own: 135° a second.</summary>
    public const float TurnSpeed = 0.75f * MathF.PI;

    /// <summary>How fast an actor turns to face the way they go as they set off, in radians a second, unless given: 270° a second.</summary>
    public const float SetOffSpeed = 1.5f * MathF.PI;

    /// <summary>The shortest a run of an emote counts as, in seconds.</summary>
    private const double MinRun = 0.1;

    private readonly Func<EmoteVersion, EmoteRun> runs;
    private readonly TargetPlaces? places;
    private readonly Func<uint, GameEmote?>? emotes;
    private readonly ActorTarget?[] aims;
    private readonly SeatKind?[] seats;
    private readonly IReadOnlyList<Stretch> stretches;
    private ActorSchedule? plain;

    /// <summary>Lays out <paramref name="actor"/>'s actions, with how long their emotes take from <paramref name="runs"/>, where their targets are from <paramref name="places"/>, and the game's emotes from <paramref name="emotes"/>, without which none plays seated; refuses an action joined to an open emote.</summary>
    public ActorSchedule(
        Actor actor,
        Func<EmoteVersion, EmoteRun> runs,
        TargetPlaces? places = null,
        Func<uint, GameEmote?>? emotes = null
    )
    {
        Actor = actor;
        this.runs = runs;
        this.places = places;
        this.emotes = emotes;
        aims = new ActorTarget?[actor.Actions.Count];
        seats = new SeatKind?[actor.Actions.Count];
        var layout = new Layout(actor.Position, actor.Rotation, !actor.Floats);
        var blocks = new List<ActionSpan>();
        for (var i = 0; i < actor.Actions.Count; i++)
        {
            var start = StartOf(actor.Actions[i], layout.Time);
            var turnsAt = actor.Actions[i].TurnSpeed ?? TurnSpeed;
            var acts = start;
            layout.Stand(start);
            if (actor.Actions[i] is EmoteAction emote)
            {
                var aim = AimFrom(start, layout.Position);
                aims[i] = aim?.Target;
                seats[i] = SeatOf(emote, start, aim is not null);
                // Seated, the actor doesn't turn to the target.
                layout.Turn(i, aim is { } aimed && seats[i] is null ? aimed.Facing : emote.Rotation, turnsAt);
                acts = layout.Time;
                var next = i + 1 < actor.Actions.Count ? actor.Actions[i + 1] : null;
                var until = EndOf(i, layout.Time, next);
                Endless = double.IsPositiveInfinity(until);
                End = Endless ? layout.Time + RunOf(i).EndOf(ActionEditing.MinTimes) : until;
                layout.Emote(i, emote, until, SkipOf(i));
            }
            else
            {
                var move = (MoveAction)actor.Actions[i];
                layout.Move(i, move, GaitSpeeds.Default.Of(move.Gait));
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

    /// <summary>The same actor laid out with no targets and no places for them; itself when it has none.</summary>
    public ActorSchedule Plain =>
        plain ??=
            Actor.Targets.Count == 0
                ? this
                : new ActorSchedule(Actor with { Targets = ChangePoints<ActorTarget>.None }, runs, null, emotes);

    /// <summary>The target emote <paramref name="action"/> is aimed at, or null when it isn't, or isn't an emote.</summary>
    public ActorTarget? AimOf(int action) => aims[action];

    /// <summary>The target holding at <paramref name="time"/>, nobody before the first flag; null when the actor has no flags.</summary>
    public ActorTarget? TargetAt(double time)
    {
        if (Actor.Targets.Count == 0)
            return null;
        return Actor.Targets.IndexAt(time) is { } index ? Actor.Targets.Points[index].Value : ActorTarget.Nobody;
    }

    /// <summary>The expression holding at <paramref name="time"/>, none before the first flag; null when the actor has no expression flags.</summary>
    public ActorExpression? ExpressionAt(double time)
    {
        if (Actor.Expressions.Count == 0)
            return null;
        return Actor.Expressions.IndexAt(time) is { } index
            ? Actor.Expressions.Points[index].Value
            : ActorExpression.None;
    }

    /// <summary>The sitting holding at <paramref name="time"/>, standing before the first flag; null when the actor has no sitting flags.</summary>
    public ActorSitting? SittingAt(double time)
    {
        if (Actor.Sitting.Count == 0)
            return null;
        return Actor.Sitting.IndexAt(time) is { } index ? Actor.Sitting.Points[index].Value : ActorSitting.Standing;
    }

    /// <summary>Another actor laid out with the same runs, places and emotes.</summary>
    public ActorSchedule With(Actor actor) => new(actor, runs, places, emotes);

    /// <summary>The same actor laid out with other lengths for their emotes' runs, and other emotes to know them by.</summary>
    internal ActorSchedule With(Func<EmoteVersion, EmoteRun> runs, Func<uint, GameEmote?>? emotes) =>
        new(Actor, runs, places, emotes);

    /// <summary>The same actor laid out with their targets at other places.</summary>
    internal ActorSchedule With(TargetPlaces places) => new(Actor, runs, places, emotes);

    /// <summary>True when the game's emotes were given, so emotes can play seated.</summary>
    internal bool KnowsEmotes => emotes is not null;

    /// <summary>The version emote <paramref name="action"/> plays: aimed or not, and seated or standing.</summary>
    public EmoteVersion VersionOf(int action) =>
        new(((EmoteAction)Actor.Actions[action]).Emote, aims[action] is not null, seats[action]);

    /// <summary>How long <paramref name="version"/> takes the actor, as for an emote that isn't an action; a run under the shortest a run counts as or not finite counts as that.</summary>
    public EmoteRun RunOf(EmoteVersion version)
    {
        var (opening, seconds) = runs(version);
        return new EmoteRun(
            double.IsFinite(opening) ? Math.Max(opening, 0.0) : 0.0,
            double.IsFinite(seconds) ? Math.Max(seconds, MinRun) : MinRun
        );
    }

    /// <summary>How long emote <paramref name="action"/> takes the actor, in the version it plays, its opening shorter by what it skips; a run under the shortest a run counts as or not finite counts as that; the opening is below 0 when the skip goes past it.</summary>
    public EmoteRun RunOf(int action)
    {
        var full = FullRunOf(action);
        return full with { Opening = full.Opening - SkipOf(action) };
    }

    /// <summary>How far into emote <paramref name="action"/> it begins: what it skips, leaving at least the shortest a run counts as of its first run.</summary>
    public double SkipOf(int action) => SkipOf(action, ((EmoteAction)Actor.Actions[action]).Skip);

    /// <summary>How far into emote <paramref name="action"/> it would begin skipping <paramref name="seconds"/>, held as <see cref="SkipOf(int)"/> holds it.</summary>
    internal double SkipOf(int action, double seconds)
    {
        var full = FullRunOf(action);
        var most = Math.Max(full.Opening + full.Seconds - MinRun, 0.0);
        return double.IsFinite(seconds) ? Math.Clamp(seconds, 0.0, most) : 0.0;
    }

    /// <summary>How long emote <paramref name="action"/> takes the actor in the version it plays, before anything it skips; a run under the shortest a run counts as or not finite counts as that.</summary>
    public EmoteRun FullRunOf(int action) => RunOf(VersionOf(action));

    /// <summary>The actor with an action's turn done: as an emote begins, or as a move ends.</summary>
    public ActorMoment Turned(int action) =>
        At(Actor.Actions[action] is EmoteAction ? Blocks[action].Acts : Blocks[action].End);

    /// <summary>When the run of an emote that <paramref name="time"/> is in ends, or its first run before that.</summary>
    public double RunEnd(int action, double time)
    {
        var run = RunOf(action);
        var acts = Blocks[action].Acts;
        var count = Math.Ceiling(run.CountAt(time - acts - TimelineLength.SameSeconds));
        return acts + run.EndOf(Math.Max(count, ActionEditing.MinTimes));
    }

    /// <summary>When an action starts, with the one before it ending at <paramref name="earliest"/>.</summary>
    private static double StartOf(ActorAction action, double earliest) =>
        action.Start is { } start && start - earliest >= TimelineLength.SameSeconds ? start : earliest;

    /// <summary>The target an emote starting at <paramref name="time"/> at <paramref name="from"/> is aimed at and the way that faces it, or null when what holds then has no place apart from the actor's.</summary>
    private (ActorTarget Target, float Facing)? AimFrom(double time, Vector3 from)
    {
        if (places is null || Actor.Targets.IndexAt(time) is not { } index)
            return null;
        var target = Actor.Targets.Points[index].Value;
        if (target is not (TargetRow or TargetCharacter) || places(target, time) is not { } place)
            return null;
        var offset = place - from;
        if (CameraRotation.Sideways(offset) < TimelineLength.SameSeconds)
            return null;
        return (target, Vectors.SignedAngle(Vector3.UnitZ, offset with { Y = 0f }, Vector3.UnitY));
    }

    /// <summary>The kind of seat <paramref name="emote"/>, starting at <paramref name="start"/> and aimed or not, plays seated on: the sitting's then, when it's offered and has a version for it; null to play standing.</summary>
    private SeatKind? SeatOf(EmoteAction emote, double start, bool aimed) =>
        emotes is not null
        && SittingAt(start) is { Kind: { } kind }
        && emotes(emote.Emote) is { Offered: true } game
        && game.SeatedMain(kind, aimed) != 0
            ? kind
            : null;

    /// <summary>When emote <paramref name="action"/> ends, its turn done at <paramref name="turned"/> and <paramref name="next"/> the action after it.</summary>
    private double EndOf(int action, double turned, ActorAction? next)
    {
        var emote = (EmoteAction)Actor.Actions[action];
        if (emote.Length is EmoteLength.Times { Count: var count })
            return turned + RunOf(action).EndOf(count);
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

        /// <summary>Where the last stretch leaves the actor.</summary>
        public Vector3 Position => position;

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
