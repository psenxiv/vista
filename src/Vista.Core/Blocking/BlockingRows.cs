using Vista.Core.Editing;

namespace Vista.Core.Blocking;

/// <summary>The actors' rows on the timeline, and which row and order is selected.</summary>
public sealed class BlockingRows
{
    private readonly List<BlockingRow> rows = [];
    private int lastId;
    private int? selected;

    /// <summary>Every row in the order they were added, those with no orders too.</summary>
    public IReadOnlyList<BlockingRow> Rows => rows;

    /// <summary>The selected row, if any.</summary>
    public BlockingRow? Selected => selected is { } id ? Find(id) : null;

    /// <summary>The selected order of the selected row, if any.</summary>
    public int? SelectedOrder { get; private set; }

    /// <summary>When each listed row ends, and whether it's endless.</summary>
    public IEnumerable<(double End, bool Endless)> Ends =>
        rows.Where(r => r.Listed).Select(r => (r.Schedule.End, r.Schedule.Endless));

    /// <summary>The row with <paramref name="id"/>, if there is one.</summary>
    public BlockingRow? Find(int id) => IndexOf(id) is var index and >= 0 ? rows[index] : null;

    /// <summary>Adds a row, not selected, and gives its id.</summary>
    public int Add(CastMember who, ActorSchedule schedule)
    {
        rows.Add(new BlockingRow(++lastId, who, schedule));
        return lastId;
    }

    /// <summary>Sets who a row's actor is.</summary>
    public void SetWho(int id, CastMember who)
    {
        if (Find(id) is { } row)
            Replace(row with { Who = who });
    }

    /// <summary>The listed rows as they are, and what's selected.</summary>
    public BlockingSnapshot Snapshot() =>
        new(
            [.. rows.Where(r => r.Listed).Select(r => new BlockingPart(r.Id, r.Who, r.Schedule.Actor))],
            selected,
            SelectedOrder
        );

    /// <summary>Puts the listed rows and the selection back as they were. A row still here keeps its lengths and who it is, one that isn't is laid out with <paramref name="runs"/>, and the rows selected now and then are kept with no orders when they had none.</summary>
    public void Restore(BlockingSnapshot snapshot, Func<BlockingPart, Func<uint, EmoteRun>> runs)
    {
        var restored = snapshot.Parts.Select(part => Restored(part, runs)).ToList();
        foreach (var row in rows.Where(r => restored.All(kept => kept.Id != r.Id)))
        {
            if (row.Id == snapshot.Row)
                restored.Add(row with { Schedule = row.Schedule.With(row.Schedule.Actor with { Orders = [] }) });
            else if (row.Id == selected && !row.Listed)
                restored.Add(row);
        }

        rows.Clear();
        rows.AddRange(restored);
        lastId = Math.Max(lastId, rows.Select(r => r.Id).DefaultIfEmpty().Max());
        selected = null;
        SelectedOrder = null;
        if (snapshot.Row is { } id)
            SelectOrder(id, snapshot.Order ?? -1);
    }

    /// <summary>Selects a row and no order of it, or no row when there's none with <paramref name="id"/>; the one selected before goes if it has no orders.</summary>
    public void Select(int? id)
    {
        var left = Selected;
        selected = id is { } wanted ? Find(wanted)?.Id : null;
        SelectedOrder = null;
        if (left is { Listed: false } && left.Id != selected)
            Remove(left.Id);
    }

    /// <summary>Selects a row and an order of it, or only the row when it has no such order.</summary>
    public void SelectOrder(int id, int order)
    {
        if (Find(id) is not { } row)
            return;
        Select(id);
        SelectedOrder = HasOrder(row, order) ? order : null;
    }

    /// <summary>Gives a row another actor, and selects <paramref name="order"/> when given, or keeps the selected one while there is one; a listed row left with no orders is removed.</summary>
    public void Set(int id, Actor actor, int? order = null)
    {
        if (Find(id) is not { } row)
            return;
        if (row.Listed && actor.Orders.Count == 0)
        {
            Remove(id);
            return;
        }

        if (!ReferenceEquals(actor, row.Schedule.Actor))
            Replace(row with { Schedule = row.Schedule.With(actor) });
        if ((order ?? KeptOrder(id)) is { } wanted)
            SelectOrder(id, wanted);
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
        rows.RemoveAll(r => r.Id == id);
        if (selected != id)
            return;
        selected = null;
        SelectedOrder = null;
    }

    private int IndexOf(int id) => ListEdit.IndexOf(rows, r => r.Id == id);

    private int? KeptOrder(int id) => id == selected ? SelectedOrder : null;

    /// <summary>The row of <paramref name="part"/>, its schedule kept when its actor is the same.</summary>
    private BlockingRow Restored(BlockingPart part, Func<BlockingPart, Func<uint, EmoteRun>> runs)
    {
        if (Find(part.Id) is not { } row)
            return new BlockingRow(part.Id, part.Who, new ActorSchedule(part.Actor, runs(part)));
        return row.Schedule.Actor == part.Actor ? row : row with { Schedule = row.Schedule.With(part.Actor) };
    }

    private void Replace(BlockingRow row) => rows[IndexOf(row.Id)] = row;

    private static bool HasOrder(BlockingRow row, int order) => order >= 0 && order < row.Schedule.Blocks.Count;
}
