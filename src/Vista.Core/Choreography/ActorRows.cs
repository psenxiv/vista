using System.Numerics;
using Vista.Core.Editing;

namespace Vista.Core.Choreography;

/// <summary>The actors' rows on the timeline, and which row and action is selected.</summary>
public sealed class ActorRows
{
    /// <summary>How far a character not on the timeline moves, in yalms, before the rows aiming at them are laid out again.</summary>
    public const float TargetMoved = 0.25f;

    private readonly List<ActorRow> rows = [];
    private readonly TargetPlaces places;

    // Where each character not on the timeline was when rows aiming at them were last laid out.
    private readonly List<(ActorCharacter Who, Vector3 Feet)> used = [];

    // The characters the last Seen found had appeared, gone or moved.
    private readonly List<ActorCharacter> moved = [];
    private int lastId;
    private int lastCasting;

    // One more each time the rows are cleared for another choreography or scene.
    private int choreography;
    private int? selected;

    // The actions Ctrl added to the selection, besides the selected one.
    private readonly List<(int Row, int Action)> picked = [];

    private readonly List<(double End, bool Endless)> ends = [];

    public ActorRows() => places = PlaceOf;

    /// <summary>Every row in its order on the timeline, those with no actions too.</summary>
    public IReadOnlyList<ActorRow> Rows => rows;

    /// <summary>The selected row, if any.</summary>
    public ActorRow? Selected => selected is { } id ? Find(id) : null;

    /// <summary>One more each time a row's who, actor, placing or listing changes, or the order; not when it's laid out again or selected.</summary>
    public int Version { get; private set; }

    /// <summary>The selected action of the selected row, if any.</summary>
    public int? SelectedAction { get; private set; }

    /// <summary>The selected flag of the selected row, on either of its rows of flags, if any.</summary>
    public FlagAt? SelectedFlag { get; private set; }

    /// <summary>Whether the selected move's mark, or with no action selected the listed row's start, is held above the ground; null when neither is selected.</summary>
    public bool? SelectedFloats =>
        Selected is not { } row ? null
        : SelectedAction is { } action ? (row.Schedule.Actor.Actions[action] as MoveAction)?.Floats
        : row.Listed ? row.Schedule.Actor.Floats
        : null;

    /// <summary>Every selected action, by row and index: those Ctrl added, then the selected one.</summary>
    public IReadOnlyList<(int Row, int Action)> Picked =>
        selected is { } row && SelectedAction is { } action ? [.. picked, (row, action)] : picked;

    /// <summary>Every selected action, by row and index, as they're on the timeline: from the top row down, and in time order along each.</summary>
    public IReadOnlyList<(int Row, int Action)> PickedInOrder =>
        [.. Picked.OrderBy(pick => IndexOf(pick.Row)).ThenBy(pick => pick.Action)];

    /// <summary>What's selected now, kept as it is when the selection changes.</summary>
    public RowsSelection Selection => new(choreography, selected, SelectedAction, SelectedFlag, [.. Picked]);

    /// <summary>When each listed row ends, its last flag and room for its name counted, and whether it's endless, in a list filled afresh at each call.</summary>
    public IReadOnlyList<(double End, bool Endless)> Ends
    {
        get
        {
            ends.Clear();
            foreach (var row in rows)
                if (row.Listed)
                    ends.Add(
                        (Math.Max(row.Schedule.End, TimelineLength.FlagsEnd(row.Schedule.Actor)), row.Schedule.Endless)
                    );
            return ends;
        }
    }

    /// <summary>True when a listed row has a flag for a character not on the timeline, so where they are is needed.</summary>
    public bool SeesCharacters
    {
        get
        {
            for (var i = 0; i < rows.Count; i++)
                if (
                    rows[i].Listed
                    && TargetsAny(rows[i], t => t is TargetCharacter { Who: var who } && RowOf(who) is null)
                )
                    return true;
            return false;
        }
    }

    /// <summary>The row with <paramref name="id"/>, if there is one.</summary>
    public ActorRow? Find(int id) => IndexOf(id) is var index and >= 0 ? rows[index] : null;

    /// <summary>The first listed row whose actor resembles <paramref name="who"/>, if any.</summary>
    public ActorRow? RowOf(ActorCharacter who)
    {
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Listed && rows[i].Who.Resembles(who))
                return rows[i];
        return null;
    }

    /// <summary>Adds a row, not selected, and gives its id.</summary>
    public int Add(ActorCharacter who, ActorSchedule schedule)
    {
        rows.Add(new ActorRow(++lastId, who, schedule.With(places)));
        return lastId;
    }

    /// <summary>Sets who a row's actor is; the version moves only when that changes.</summary>
    public void SetWho(int id, ActorCharacter who)
    {
        if (Find(id) is not { } row || row.Who == who)
            return;
        Replace(row with { Who = who });
        Version++;
        if (!row.Who.Resembles(who))
            RelayAimingAt(id, row.Who, who);
    }

    /// <summary>True when a row's actions can be given to a character whose own row is <paramref name="taker"/>: it's listed, and they have none.</summary>
    public bool CanReassign(int id, int? taker) => taker is null && Find(id) is { Listed: true };

    /// <summary>Gives a row's actor to another character, whose emotes take as long as <paramref name="runs"/> says and are known by <paramref name="emotes"/>.</summary>
    public void Reassign(
        int id,
        ActorCharacter who,
        Func<EmoteVersion, EmoteRun> runs,
        Func<uint, GameEmote?>? emotes = null
    )
    {
        if (Find(id) is not { } row)
            return;
        Replace(row with { Who = who, Casting = ++lastCasting, Schedule = row.Schedule.With(runs, emotes) });
        Version++;
        RelayAimingAt(id, row.Who, who);
    }

    /// <summary>Records where characters not on the timeline are, laying out again the rows aiming at any that appeared, went or moved more than <see cref="TargetMoved"/> since they were last used.</summary>
    public void Seen(IReadOnlyList<(ActorCharacter Who, Vector3 Feet)> characters)
    {
        moved.Clear();
        for (var i = 0; i < rows.Count; i++)
        {
            var points = rows[i].Schedule.Actor.Targets.Points;
            for (var j = 0; j < points.Count; j++)
                if (points[j].Value is TargetCharacter { Who: var who } && RowOf(who) is null)
                    Track(who, characters);
        }

        if (moved.Count > 0)
            RelayTargeting(t => t is TargetCharacter { Who: var who } && moved.Exists(who.Resembles));
    }

    /// <summary>The listed rows as they are, and what's selected.</summary>
    public ChoreographySnapshot Snapshot() =>
        new(
            [
                .. rows.Where(r => r.Listed)
                    .Select(r => new ActorEntry(r.Id, r.Who, r.Schedule.Actor)
                    {
                        Casting = r.Casting,
                        Placed = r.Placed,
                    }),
            ],
            selected,
            SelectedAction
        );

    /// <summary>Takes every row away, for another choreography's or scene's to be put in.</summary>
    public void Clear()
    {
        Restore(new ChoreographySnapshot([], null, null), _ => _ => default);
        choreography++;
    }

    /// <summary>Puts the listed rows and the selection back as they were; a row that's gone is laid out with <paramref name="runs"/> and <paramref name="emotes"/>.</summary>
    public void Restore(
        ChoreographySnapshot snapshot,
        Func<ActorEntry, Func<EmoteVersion, EmoteRun>> runs,
        Func<uint, GameEmote?>? emotes = null
    )
    {
        var restored = snapshot.Actors.Select(entry => Restored(entry, runs, emotes)).ToList();
        // A row that was selected with no actions stays, unless it was placed since.
        if (snapshot.Row is { } kept && restored.All(r => r.Id != kept) && Find(kept) is { Placed: false } unlisted)
            restored.Add(
                unlisted with
                {
                    Schedule = unlisted.Schedule.With(
                        unlisted.Schedule.Actor with
                        {
                            Actions = [],
                            Targets = ChangePoints<ActorTarget>.None,
                            Expressions = ChangePoints<ActorExpression>.None,
                            Sitting = ChangePoints<ActorSitting>.None,
                        }
                    ),
                }
            );

        // The rows whose schedule the restore changes, those it takes away or brings back among them, as they were and are.
        var changed = rows.Concat(restored)
            .Where(r => !ReferenceEquals(Find(r.Id)?.Schedule, restored.Find(n => n.Id == r.Id)?.Schedule))
            .ToList();
        rows.Clear();
        rows.AddRange(restored);
        RelayTargeting(t => changed.Exists(r => Aims(t, r.Id, r.Who)));
        picked.Clear();
        lastId = Math.Max(lastId, rows.Select(r => r.Id).Concat(rows.SelectMany(AimedRows)).DefaultIfEmpty().Max());
        var flag = SelectedFlag;
        var was = selected;
        selected = null;
        SelectedAction = null;
        SelectedFlag = null;
        Version++;
        if (snapshot.Row is { } id)
        {
            SelectAction(id, snapshot.ActionIndex ?? -1);
            if (id == was && SelectedAction is null && flag is { } held && Selected is { } row && row.Has(held))
                SelectedFlag = held;
        }
    }

    /// <summary>Adds an action to the selection, as Ctrl+click does, or takes it out when it's in; the one added becomes the selected one, and taking out the selected one selects the last added.</summary>
    public void Pick(int id, int action)
    {
        if (Find(id) is not { } row || !HasAction(row, action))
            return;
        var key = (id, action);
        if (selected is not { } now || SelectedAction is not { } current)
        {
            SelectAction(id, action);
            return;
        }

        if ((now, current) == key)
        {
            if (picked.Count == 0)
            {
                SelectedAction = null;
                return;
            }

            (selected, SelectedAction) = picked[^1];
            picked.RemoveAt(picked.Count - 1);
            return;
        }

        if (picked.Remove(key))
            return;
        picked.Add((now, current));
        (selected, SelectedAction) = key;
    }

    /// <summary>Deletes every picked action, leaving the selected row selected with none.</summary>
    public void DeletePicked()
    {
        var picks = Picked.ToList();
        var order = picks.Select(p => p.Row).Distinct().OrderBy(id => id == selected).ToList();
        foreach (var id in order)
        {
            if (Find(id) is not { } row)
                continue;
            Set(
                id,
                ActionEditing.Delete(row.Schedule, picks.Where(p => p.Row == id).Select(p => p.Action)),
                action: -1
            );
        }
    }

    /// <summary>Selects a row and no action of it, or no row when there's none with <paramref name="id"/>; the one selected before goes if it has no actions.</summary>
    public void Select(int? id)
    {
        picked.Clear();
        var left = Selected;
        selected = id is { } wanted ? Find(wanted)?.Id : null;
        SelectedAction = null;
        SelectedFlag = null;
        if (left is { Listed: false } && left.Id != selected)
            Drop(left.Id);
    }

    /// <summary>Selects a row and an action of it, or only the row when it has no such action.</summary>
    public void SelectAction(int id, int action)
    {
        if (Find(id) is not { } row)
            return;
        Select(id);
        SelectedAction = HasAction(row, action) ? action : null;
    }

    /// <summary>Selects a row and a flag of it, or only the row when it has no such flag.</summary>
    public void SelectFlag(int id, FlagAt flag)
    {
        if (Find(id) is not { } row)
            return;
        Select(id);
        SelectedFlag = row.Has(flag) ? flag : null;
    }

    /// <summary>Gives a row another actor, and selects <paramref name="flag"/> or <paramref name="action"/> when given, or keeps the selected one while there is one; a listed row left with no actions is placed, so it stays listed.</summary>
    public void Set(int id, Actor actor, int? action = null, FlagAt? flag = null)
    {
        if (Find(id) is not { } row)
            return;
        if (!ReferenceEquals(actor, row.Schedule.Actor))
        {
            picked.Clear();
            Give(row, actor);
        }

        if (flag is { } flagged)
        {
            SelectFlag(id, flagged);
            return;
        }

        if ((action ?? KeptAction(id)) is { } wanted)
            SelectAction(id, wanted);
        else if (id == selected && SelectedFlag is { } held && !Find(id)!.Has(held))
            SelectedFlag = null;
    }

    /// <summary>Gives a row back the actor and the placing it has in <paramref name="was"/>, selecting it and no flag for <paramref name="flagless"/>, or keeping what's selected.</summary>
    public void PutBack(ActorRow was, bool flagless)
    {
        Set(was.Id, was.Schedule.Actor, flag: flagless ? new FlagAt(FlagLane.Sitting, -1) : null);
        if (Find(was.Id) is { } row)
            Replace(row with { Placed = was.Placed });
    }

    /// <summary>Gives a row the actor a field typed with <paramref name="typed"/> selected made, changing the selection only while it's still that; dropped once the rows are of another choreography.</summary>
    public void Revise(int id, Actor actor, RowsSelection typed)
    {
        if (Selection == typed)
            Set(id, actor);
        else if (typed.Choreography == choreography && Find(id) is { } row)
            Give(row, actor);
    }

    /// <summary>Changes how a row's actor is seated from <paramref name="time"/>, selecting the flag that does only while <paramref name="typed"/> is still selected.</summary>
    public SeatOutcome SeatFrom(int id, double time, Func<ActorSitting, ActorSitting> change, RowsSelection typed)
    {
        if (
            typed.Choreography != choreography
            || Find(id) is not { } row
            || row.Schedule.SittingAt(time) is not { Seated: true } now
        )
            return SeatOutcome.Unchanged;
        var before = row.Schedule.Actor;
        var (actor, flag) = FlagEditing.AddSitting(before, time, change(now));
        if (flag < 0)
            return SeatOutcome.Unchanged;
        if (Selection == typed)
        {
            Set(id, actor, flag: new FlagAt(FlagLane.Sitting, flag));
            return SeatOutcome.Selected;
        }

        Give(row, actor);
        // A flag put in before the selected one moves it along.
        if (
            id == selected
            && SelectedFlag is { Lane: FlagLane.Sitting } held
            && held.Index >= flag
            && actor.Sitting.Count > before.Sitting.Count
        )
            SelectedFlag = held with { Index = held.Index + 1 };
        return SeatOutcome.Seated;
    }

    /// <summary>Changes the seat of a row's sitting flag at <paramref name="time"/>, unless it's gone or the rows are of another choreography than <paramref name="typed"/>.</summary>
    public void SetSeat(int id, double time, Func<ActorSitting, ActorSitting> change, RowsSelection typed)
    {
        if (
            typed.Choreography != choreography
            || Find(id) is not { } row
            || row.Schedule.Actor.Sitting.IndexAt(time) is not { } flag
        )
            return;
        var actor = row.Schedule.Actor;
        var found = actor.Sitting.Points[flag];
        if (Math.Abs(found.Time - time) < TimelineLength.SameSeconds)
            Give(row, FlagEditing.SetSitting(actor, flag, change(found.Value)));
    }

    /// <summary>Gives a row another actor and marks it placed, so that it's listed with no actions.</summary>
    public void Place(int id, Actor actor)
    {
        if (Find(id) is not { } row)
            return;
        Replace(row with { Placed = true, Schedule = row.Schedule.With(actor) });
        Version++;
        RelayAimingAt(id, row.Who);
    }

    /// <summary>Lays a row's actor out again with other lengths for their emotes' runs, known by <paramref name="emotes"/>.</summary>
    public void Relay(int id, Func<EmoteVersion, EmoteRun> runs, Func<uint, GameEmote?>? emotes = null)
    {
        if (Find(id) is not { } row)
            return;
        Replace(row with { Schedule = row.Schedule.With(runs, emotes) });
        RelayAimingAt(id, row.Who);
    }

    /// <summary>Moves listed row <paramref name="id"/> beside listed row <paramref name="onto"/>, after it when it's below, before it when above; unlisted rows keep their places. True when the order changed.</summary>
    public bool Move(int id, int onto)
    {
        var slots = Enumerable.Range(0, rows.Count).Where(i => rows[i].Listed).ToArray();
        var listed = slots.Select(i => rows[i]).ToArray();
        var (from, to) = (Array.FindIndex(listed, r => r.Id == id), Array.FindIndex(listed, r => r.Id == onto));
        if (from < 0 || to < 0 || BlockMove.Order(listed.Length, [from], from, to) is not { } order)
            return false;
        var reordered = BlockMove.Apply(listed, order);
        for (var i = 0; i < slots.Length; i++)
            rows[slots[i]] = reordered[i];
        Version++;
        return true;
    }

    /// <summary>Removes a row, deselecting it.</summary>
    public void Remove(int id)
    {
        Drop(id);
        Version++;
    }

    /// <summary>Removes a row, deselecting it, leaving the version.</summary>
    private void Drop(int id)
    {
        var who = Find(id)?.Who;
        rows.RemoveAll(r => r.Id == id);
        picked.RemoveAll(p => p.Row == id);
        if (who is not null)
            RelayAimingAt(id, who);
        if (selected != id)
            return;
        selected = null;
        SelectedAction = null;
        SelectedFlag = null;
    }

    // A plain loop, since this is asked several times a row each frame.
    private int IndexOf(int id)
    {
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Id == id)
                return i;
        return -1;
    }

    /// <summary>Where <paramref name="target"/> is at <paramref name="time"/>: a row's actor as laid out without their own targets, a character who is a listed row's actor as that row is, or another character where they were last used.</summary>
    private Vector3? PlaceOf(ActorTarget target, double time) =>
        target switch
        {
            TargetRow { Row: var id } => Find(id)?.Schedule.Plain.At(time).Position,
            TargetCharacter { Who: var who } when RowOf(who) is { } row => row.Schedule.Plain.At(time).Position,
            TargetCharacter { Who: var who } => IndexOf(used, who) is var at and >= 0 ? used[at].Feet : null,
            _ => null,
        };

    /// <summary>Records where <paramref name="who"/> is now, when they appeared, went or moved more than <see cref="TargetMoved"/> since they were last used.</summary>
    private void Track(ActorCharacter who, IReadOnlyList<(ActorCharacter Who, Vector3 Feet)> characters)
    {
        var had = IndexOf(used, who);
        var now = IndexOf(characters, who);
        if (had < 0 && now < 0)
            return;
        if (had < 0)
            used.Add(characters[now]);
        else if (now < 0)
            used.RemoveAt(had);
        else if (Vector3.Distance(used[had].Feet, characters[now].Feet) > TargetMoved)
            used[had] = characters[now];
        else
            return;
        moved.Add(who);
    }

    /// <summary>Lays out again the rows aiming at row <paramref name="id"/>, or at a character resembling <paramref name="who"/> or <paramref name="was"/>.</summary>
    private void RelayAimingAt(int id, ActorCharacter who, ActorCharacter? was = null) =>
        RelayTargeting(t => Aims(t, id, who) || (was is not null && Aims(t, id, was)));

    /// <summary>True when <paramref name="target"/> is row <paramref name="id"/> or a character resembling <paramref name="who"/>.</summary>
    private static bool Aims(ActorTarget target, int id, ActorCharacter who) =>
        target switch
        {
            TargetRow { Row: var aimed } => aimed == id,
            TargetCharacter { Who: var aimed } => aimed.Resembles(who),
            _ => false,
        };

    /// <summary>The ids of the rows <paramref name="row"/>'s flags aim at.</summary>
    private static IEnumerable<int> AimedRows(ActorRow row) =>
        row.Schedule.Actor.Targets.Points.Select(p => p.Value).OfType<TargetRow>().Select(t => t.Row);

    /// <summary>Lays out again, once each, the rows with a flag for a target that <paramref name="affected"/> picks.</summary>
    private void RelayTargeting(Func<ActorTarget, bool> affected)
    {
        for (var i = 0; i < rows.Count; i++)
            if (TargetsAny(rows[i], affected))
                rows[i] = rows[i] with { Schedule = rows[i].Schedule.With(places) };
    }

    private static bool TargetsAny(ActorRow row, Func<ActorTarget, bool> match)
    {
        var points = row.Schedule.Actor.Targets.Points;
        for (var i = 0; i < points.Count; i++)
            if (match(points[i].Value))
                return true;
        return false;
    }

    // A plain loop, since this is asked for each targeted character each frame.
    private static int IndexOf(IReadOnlyList<(ActorCharacter Who, Vector3 Feet)> characters, ActorCharacter who)
    {
        for (var i = 0; i < characters.Count; i++)
            if (characters[i].Who.Resembles(who))
                return i;
        return -1;
    }

    private int? KeptAction(int id) => id == selected ? SelectedAction : null;

    /// <summary>The row of <paramref name="entry"/>, its schedule kept when its actor and their character are the same.</summary>
    private ActorRow Restored(
        ActorEntry entry,
        Func<ActorEntry, Func<EmoteVersion, EmoteRun>> runs,
        Func<uint, GameEmote?>? emotes
    )
    {
        if (Find(entry.Id) is not { } row || row.Casting != entry.Casting)
            return new ActorRow(entry.Id, entry.Who, new ActorSchedule(entry.Actor, runs(entry), places, emotes))
            {
                Casting = entry.Casting,
                Placed = entry.Placed,
            };
        var placed = row.Placed == entry.Placed ? row : row with { Placed = entry.Placed };
        return placed.Schedule.Actor == entry.Actor
            ? placed
            : placed with
            {
                Schedule = row.Schedule.With(entry.Actor),
            };
    }

    /// <summary>Lays a row out with <paramref name="actor"/> when that's another; a listed one left with no actions is placed.</summary>
    private void Give(ActorRow row, Actor actor)
    {
        if (ReferenceEquals(actor, row.Schedule.Actor))
            return;
        Replace(
            row with
            {
                Placed = row.Placed || (row.Listed && actor.Actions.Count == 0),
                Schedule = row.Schedule.With(actor),
            }
        );
        Version++;
        RelayAimingAt(row.Id, row.Who);
    }

    private void Replace(ActorRow row) => rows[IndexOf(row.Id)] = row;

    private static bool HasAction(ActorRow row, int action) => action >= 0 && action < row.Schedule.Blocks.Count;
}
