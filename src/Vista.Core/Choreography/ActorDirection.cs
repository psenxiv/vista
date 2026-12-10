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
    /// <summary>The seat whose state and body shift apply, through a stand-up's run too; null while the body stands.</summary>
    public ActorSitting? Seated { get; init; }

    /// <summary>True while the stand-in is a seat's stand-up.</summary>
    public bool StandsUp { get; init; }

    /// <summary>What the game is told the seat holds as an emote starts in it; null while the body stands or stands up.</summary>
    public SeatHold? Hold { get; init; }

    /// <summary>The version of the emote playing, an action's as it was laid out and a seat's own unaimed and standing; null while none plays.</summary>
    public EmoteVersion? Version { get; init; }

    /// <summary>Which animation is shown, started afresh when it changes.</summary>
    public AnimationKey Key =>
        new(
            Moment.Activity,
            Moment.Emote?.Emote,
            Moment.Emote?.Skip ?? 0.0,
            Aim is not null,
            Moment.Began,
            Version?.Seat
        );

    /// <summary>What an actor with <paramref name="schedule"/> does at <paramref name="time"/>, their emotes found in <paramref name="emotes"/> and each kind of seat's own in <paramref name="seats"/>.</summary>
    public static ActorDirection At(
        ActorSchedule schedule,
        double time,
        Func<uint, GameEmote?> emotes,
        Func<SeatKind, SeatEmotes?> seats
    )
    {
        var moment = schedule.At(time);
        var run = moment is { Emote: not null, ActionIndex: { } emoting } ? schedule.FullRunOf(emoting) : default;
        var seat =
            schedule.KnowsEmotes && schedule.Actor.Sitting.Count > 0
                ? Seat(schedule, Math.Max(time, 0.0), moment, run, emotes, seats)
                : new Seating(moment, run, null, false, 0);
        (moment, run) = (seat.Moment, seat.Run);
        var emote = moment.Emote is { } action ? emotes(action.Emote) : null;
        // The game plays an emote that doesn't loop once, so one played again is played afresh each run.
        if (emote is { Loops: false })
            moment = moment.InItsRun(run);
        var weapon = Weapon.At(schedule, time, id => emotes(id)?.Weapon ?? WeaponChange.None);
        var face = schedule.ExpressionAt(time) is { Emote: not 0 } expression ? expression.Emote : (uint?)null;
        var aim = moment.ActionIndex is { } index ? schedule.AimOf(index) : null;
        return new ActorDirection(moment, emote, run, weapon, schedule.TargetAt(time), aim, face)
        {
            Seated = seat.Seated,
            StandsUp = seat.StandsUp,
            Hold =
                !seat.StandsUp && seat.Seated?.Kind is { } kind && seats(kind) is { } own && emotes(own.Sit) is { } sit
                    ? new SeatHold(sit, seat.Pose)
                    : null,
            Version = moment is { Activity: Activity.Emoting, Emote: { } played }
                ? moment.ActionIndex is { } i
                    ? schedule.VersionOf(i)
                    : new EmoteVersion(played.Emote, false)
                : null,
        };
    }

    /// <summary>True when this is started over <paramref name="shown"/>, shown for action <paramref name="shownAction"/>: as the key changes, but while <paramref name="dragging"/> only as the action, what the actor does in it or the seat its version plays on changes, or as a seat's own emote standing in for none changes or begins again.</summary>
    public bool StartsOver(AnimationKey? shown, int? shownAction, bool dragging)
    {
        var now = Key;
        if (!dragging)
            return shown != now;
        if (Moment.ActionIndex != shownAction || Moment.Activity != shown?.Activity || now.Seat != shown?.Seat)
            return true;
        return Moment is { ActionIndex: null, Activity: Activity.Emoting }
            && (now.Emote != shown?.Emote || now.Began != shown?.Began);
    }

    /// <summary>When sitting flag <paramref name="flag"/>'s seat first shows: at the flag, or once what's under way then stops playing; the flag's time when another seat shows first.</summary>
    public static double SeatShows(
        ActorSchedule schedule,
        int flag,
        Func<uint, GameEmote?> emotes,
        Func<SeatKind, SeatEmotes?> seats
    )
    {
        var point = schedule.Actor.Sitting.Points[flag];
        // The seat can only begin to show where something stops: at a flag, or as a block turns, acts or ends.
        var times = schedule
            .Blocks.SelectMany(block => new[] { block.Start, block.Acts, block.End })
            .Concat(schedule.Actor.Sitting.Points.Select(p => p.Time))
            .Where(time => time > point.Time)
            .Order()
            .Prepend(point.Time);
        foreach (var time in times)
            if (At(schedule, time, emotes, seats) is { StandsUp: false, Seated: { } seat })
                return seat == point.Value ? time : point.Time;
        return point.Time;
    }

    /// <summary>What the sitting row makes of <paramref name="moment"/>: the action under way unless a flag cut it, or else the seat's own emote standing in for none, a stand-up, or standing.</summary>
    private static Seating Seat(
        ActorSchedule schedule,
        double time,
        ActorMoment moment,
        EmoteRun run,
        Func<uint, GameEmote?> emotes,
        Func<SeatKind, SeatEmotes?> seats
    )
    {
        var flags = schedule.Actor.Sitting.Points;
        var last = moment.ActionIndex ?? LastStarted(schedule, time);
        var cut = last is { } started ? CutOf(schedule, started, emotes) : null;

        // A turn is never cut, and an emote plays until the flag that cuts it, seated when it was laid out to be.
        if (
            moment.ActionIndex is { } index
            && (cut is not { } at || moment.Activity != Activity.Emoting || time + TimelineLength.SameSeconds < at)
        )
        {
            var seated = moment.Activity == Activity.Emoting && schedule.VersionOf(index).Seat is not null;
            var sitting = seated ? schedule.SittingAt(time) : null;
            var pose = sitting is { Kind: { } on } && seats(on) is { } own ? own.PoseOf(sitting.Pose) : 0;
            return new Seating(moment, run, sitting, false, pose);
        }

        if (LastChange(flags, time) is not { } change)
            return new Seating(moment, run, null, false, 0);
        var flag = flags[change];
        var from = change > 0 ? flags[change - 1].Value : ActorSitting.Standing;
        // When the last action stopped playing: where a flag cut it, after its turn, or at its block's end.
        var played =
            last is not { } j ? 0.0
            : cut is { } c ? Math.Max(c, schedule.Blocks[j].Acts)
            : schedule.Blocks[j].End;
        // After an action that played since the flag, the actor is put straight back as the row says, with no movement into it.
        var resumed = played > flag.Time + TimelineLength.SameSeconds;
        var began = resumed ? played : flag.Time;
        if (flag.Value.Kind is { } kind)
        {
            if (seats(kind) is not { } seat)
                return Standing(moment, began, time);
            var held = seat.EmoteFor(flag.Value.Pose);
            var heldRun = schedule.RunOf(new EmoteVersion(held, false));
            var sameKind = from.Kind == kind;
            // Sitting down into a pose, the sit's opening plays first and the pose's movement follows it.
            if (!resumed && !sameKind && held != seat.Sit)
            {
                var sitRun = schedule.RunOf(new EmoteVersion(seat.Sit, false));
                var sat = flag.Time + sitRun.Opening;
                if (time < sat)
                    return new Seating(
                        StandIn(moment, seat.Sit, new EmoteLength.Open(), began, 0.0, time),
                        sitRun,
                        schedule.SittingAt(time),
                        false,
                        0
                    );
                began = sat;
            }

            // The sit's only opening sits down, so within its kind it starts past it.
            var skip = resumed || (held == seat.Sit && sameKind) ? heldRun.Opening : 0.0;
            var holding = StandIn(moment, held, new EmoteLength.Open(), began, skip, time);
            return new Seating(holding, heldRun, schedule.SittingAt(time), false, seat.PoseOf(flag.Value.Pose));
        }

        if (!resumed && from.Kind is { } old && seats(old) is { } left)
        {
            var upRun = schedule.RunOf(new EmoteVersion(left.StandUp, false));
            var stood = flag.Time + upRun.EndOf(1);
            if (time < stood)
                return new Seating(
                    StandIn(moment, left.StandUp, new EmoteLength.Times(1), began, 0.0, time),
                    upRun,
                    from,
                    true,
                    0
                );
            began = stood;
        }

        return Standing(moment, began, time);
    }

    /// <summary>The index of the last block started by <paramref name="time"/>, or null before the first.</summary>
    private static int? LastStarted(ActorSchedule schedule, double time)
    {
        for (var i = schedule.Blocks.Count - 1; i >= 0; i--)
            if (schedule.Blocks[i].Start <= time)
                return i;
        return null;
    }

    /// <summary>When the first flag changing the seat or pose inside action <paramref name="action"/>'s block cuts it, a Standing flag only when it plays seated; null for none, or for an action other than an offered emote.</summary>
    private static double? CutOf(ActorSchedule schedule, int action, Func<uint, GameEmote?> emotes)
    {
        if (schedule.Actor.Actions[action] is not EmoteAction emote || emotes(emote.Emote) is not { Offered: true })
            return null;
        var block = schedule.Blocks[action];
        var flags = schedule.Actor.Sitting.Points;
        var seated = schedule.VersionOf(action).Seat is not null;
        for (var i = 0; i < flags.Count; i++)
            if (
                flags[i].Time > block.Start + TimelineLength.SameSeconds
                && flags[i].Time < block.End
                && Changes(flags, i)
                && (seated || flags[i].Value.Seated)
            )
                return flags[i].Time;
        return null;
    }

    /// <summary>The index of the last flag by <paramref name="time"/> that changes the seat or pose, or null for none.</summary>
    private static int? LastChange(IReadOnlyList<ChangePoint<ActorSitting>> flags, double time)
    {
        for (var i = flags.Count - 1; i >= 0; i--)
            if (flags[i].Time <= time + TimelineLength.SameSeconds && Changes(flags, i))
                return i;
        return null;
    }

    /// <summary>True when flag <paramref name="index"/> sits down, stands up, or changes the kind of seat or the pose from the sitting before it.</summary>
    private static bool Changes(IReadOnlyList<ChangePoint<ActorSitting>> flags, int index)
    {
        var before = index > 0 ? flags[index - 1].Value : ActorSitting.Standing;
        var now = flags[index].Value;
        return before.Kind != now.Kind || (now.Kind is not null && before.Pose != now.Pose);
    }

    /// <summary>The actor where <paramref name="moment"/> has them, playing a seat's own <paramref name="emote"/> from <paramref name="began"/>, <paramref name="skip"/> seconds into it.</summary>
    private static ActorMoment StandIn(
        ActorMoment moment,
        uint emote,
        EmoteLength length,
        double began,
        double skip,
        double time
    ) =>
        moment with
        {
            Activity = Activity.Emoting,
            Emote = new EmoteAction(began, emote, length) { Skip = skip },
            ActionIndex = null,
            Began = began,
            Into = skip + (time - began),
            Pace = 1f,
        };

    /// <summary>The actor where <paramref name="moment"/> has them, standing with nothing playing since <paramref name="began"/>, whether or not a cut block goes on.</summary>
    private static Seating Standing(ActorMoment moment, double began, double time) =>
        new(
            moment with
            {
                Activity = Activity.Standing,
                Emote = null,
                ActionIndex = null,
                Began = began,
                Into = time - began,
                Pace = 1f,
            },
            default,
            null,
            false,
            0
        );

    /// <summary>The moment and run the sitting row leaves, the seat under it, whether it's a stand-up, and the number of the pose the game holds in the seat.</summary>
    private readonly record struct Seating(
        ActorMoment Moment,
        EmoteRun Run,
        ActorSitting? Seated,
        bool StandsUp,
        int Pose
    );
}
