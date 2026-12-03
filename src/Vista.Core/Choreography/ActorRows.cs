namespace Vista.Core.Choreography;

/// <summary>The actors' rows on the timeline, and which row and action is selected.</summary>
public sealed class ActorRows
{
    private readonly List<ActorRow> rows = [];
    private int lastId;
    private int lastCasting;
    private int? selected;

    // The actions Ctrl added to the selection, besides the selected one.
    private readonly List<(int Row, int Action)> picked = [];

    private readonly List<(double End, bool Endless)> ends = [];

    /// <summary>Every row in the order they were added, those with no actions too.</summary>
    public IReadOnlyList<ActorRow> Rows => rows;

    /// <summary>The selected row, if any.</summary>
    public ActorRow? Selected => selected is { } id ? Find(id) : null;

    /// <summary>One more each time a row's who, actor, placing or listing changes; not when it's laid out again or selected.</summary>
    public int Version { get; private set; }

    /// <summary>The selected action of the selected row, if any.</summary>
    public int? SelectedAction { get; private set; }

    /// <summary>The selected target flag of the selected row, if any.</summary>
    public int? SelectedFlag { get; private set; }

    /// <summary>Every selected action, by row and index: those Ctrl added, then the selected one.</summary>
    public IReadOnlyList<(int Row, int Action)> Picked =>
        selected is { } row && SelectedAction is { } action ? [.. picked, (row, action)] : picked;

    /// <summary>When each listed row ends, and whether it's endless, in a list filled afresh at each call.</summary>
    public IReadOnlyList<(double End, bool Endless)> Ends
    {
        get
        {
            ends.Clear();
            foreach (var row in rows)
                if (row.Listed)
                    ends.Add((row.Schedule.End, row.Schedule.Endless));
            return ends;
        }
    }

    /// <summary>The row with <paramref name="id"/>, if there is one.</summary>
    public ActorRow? Find(int id) => IndexOf(id) is var index and >= 0 ? rows[index] : null;

    /// <summary>Adds a row, not selected, and gives its id.</summary>
    public int Add(ActorCharacter who, ActorSchedule schedule)
    {
        rows.Add(new ActorRow(++lastId, who, schedule));
        return lastId;
    }

    /// <summary>Sets who a row's actor is; the version moves only when that changes.</summary>
    public void SetWho(int id, ActorCharacter who)
    {
        if (Find(id) is not { } row || row.Who == who)
            return;
        Replace(row with { Who = who });
        Version++;
    }

    /// <summary>Gives a row's actor to another character, whose emotes take as long as <paramref name="runs"/> says.</summary>
    public void Reassign(int id, ActorCharacter who, Func<uint, EmoteRun> runs)
    {
        if (Find(id) is not { } row)
            return;
        Replace(row with { Who = who, Casting = ++lastCasting, Schedule = row.Schedule.With(runs) });
        Version++;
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

    /// <summary>Puts the listed rows and the selection back as they were; a row that's gone is laid out with <paramref name="runs"/>.</summary>
    public void Restore(ChoreographySnapshot snapshot, Func<ActorEntry, Func<uint, EmoteRun>> runs)
    {
        var restored = snapshot.Actors.Select(entry => Restored(entry, runs)).ToList();
        // A row that was selected with no actions stays, unless it was placed since.
        if (snapshot.Row is { } kept && restored.All(r => r.Id != kept) && Find(kept) is { Placed: false } unlisted)
            restored.Add(
                unlisted with
                {
                    Schedule = unlisted.Schedule.With(unlisted.Schedule.Actor with { Actions = [] }),
                }
            );

        rows.Clear();
        rows.AddRange(restored);
        picked.Clear();
        lastId = Math.Max(lastId, rows.Select(r => r.Id).DefaultIfEmpty().Max());
        var flag = SelectedFlag;
        var was = selected;
        selected = null;
        SelectedAction = null;
        SelectedFlag = null;
        Version++;
        if (snapshot.Row is { } id)
        {
            SelectAction(id, snapshot.ActionIndex ?? -1);
            if (id == was && SelectedAction is null && flag is { } held && Selected is { } row && HasFlag(row, held))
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

    /// <summary>Selects a row and a target flag of it, or only the row when it has no such flag.</summary>
    public void SelectFlag(int id, int flag)
    {
        if (Find(id) is not { } row)
            return;
        Select(id);
        SelectedFlag = HasFlag(row, flag) ? flag : null;
    }

    /// <summary>Gives a row another actor, and selects <paramref name="flag"/> or <paramref name="action"/> when given, or keeps the selected one while there is one; a listed row left with no actions is placed, so it stays listed.</summary>
    public void Set(int id, Actor actor, int? action = null, int? flag = null)
    {
        if (Find(id) is not { } row)
            return;
        if (!ReferenceEquals(actor, row.Schedule.Actor))
        {
            picked.Clear();
            Replace(
                row with
                {
                    Placed = row.Placed || (row.Listed && actor.Actions.Count == 0),
                    Schedule = row.Schedule.With(actor),
                }
            );
            Version++;
        }

        if (flag is { } flagged)
        {
            SelectFlag(id, flagged);
            return;
        }

        if ((action ?? KeptAction(id)) is { } wanted)
            SelectAction(id, wanted);
        else if (id == selected && SelectedFlag is { } held && !HasFlag(Find(id)!, held))
            SelectedFlag = null;
    }

    /// <summary>Gives a row another actor and marks it placed, so that it's listed with no actions.</summary>
    public void Place(int id, Actor actor)
    {
        if (Find(id) is not { } row)
            return;
        Replace(row with { Placed = true, Schedule = row.Schedule.With(actor) });
        Version++;
    }

    /// <summary>Lays a row's actor out again with other lengths for their emotes' runs.</summary>
    public void Relay(int id, Func<uint, EmoteRun> runs)
    {
        if (Find(id) is { } row)
            Replace(row with { Schedule = row.Schedule.With(runs) });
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
        rows.RemoveAll(r => r.Id == id);
        picked.RemoveAll(p => p.Row == id);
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

    private int? KeptAction(int id) => id == selected ? SelectedAction : null;

    /// <summary>The row of <paramref name="entry"/>, its schedule kept when its actor and their character are the same.</summary>
    private ActorRow Restored(ActorEntry entry, Func<ActorEntry, Func<uint, EmoteRun>> runs)
    {
        if (Find(entry.Id) is not { } row || row.Casting != entry.Casting)
            return new ActorRow(entry.Id, entry.Who, new ActorSchedule(entry.Actor, runs(entry)))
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

    private void Replace(ActorRow row) => rows[IndexOf(row.Id)] = row;

    private static bool HasFlag(ActorRow row, int flag) => flag >= 0 && flag < row.Schedule.Actor.Targets.Count;

    private static bool HasAction(ActorRow row, int action) => action >= 0 && action < row.Schedule.Blocks.Count;
}
