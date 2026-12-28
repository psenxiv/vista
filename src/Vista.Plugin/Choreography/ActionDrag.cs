using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;

namespace Vista.Plugin.Choreography;

/// <summary>A block, or one of its edges, held by the mouse from the press until it's let go.</summary>
internal sealed class ActionDrag(ChoreographySession choreography)
{
    private readonly DragHold hold = new(choreography);
    private Press? press;

    /// <summary>The row's place on screen as it was at the press, or null with nothing held.</summary>
    public TimelineRow? Laid => press?.Laid;

    /// <summary>True when a block's right or left edge is held.</summary>
    public bool OnEdge => press is { Hit.RightEdge: true } or { Hit.LeftEdge: true };

    /// <summary>How far into its emote the block held by its left edge now begins, or null.</summary>
    public double? Skip =>
        press is { Kind: BlockDragKind.Skip } p
        && choreography.Rows.Find(p.Row) is { } row
        && p.ActionIndex < row.Schedule.Actor.Actions.Count
        && row.Schedule.Actor.Actions[p.ActionIndex] is EmoteAction
            ? row.Schedule.SkipOf(p.ActionIndex)
            : null;

    /// <summary>When the block being shifted starts, or the one being carried would if let go of now, or null with neither.</summary>
    public double? Start =>
        press switch
        {
            { Kind: BlockDragKind.Shift or BlockDragKind.ShiftWithRest } p
                when choreography.Rows.Find(p.Row) is { } row && p.ActionIndex < row.Schedule.Blocks.Count =>
                row.Schedule.Blocks[p.ActionIndex].Start,
            { Kind: BlockDragKind.Carry, To: { } to } p => StartAt(p, to),
            { Kind: BlockDragKind.Carry } p => p.Schedule.Blocks[p.ActionIndex].Start,
            _ => null,
        };

    /// <summary>True when the block held is on row <paramref name="row"/>.</summary>
    public bool IsOn(int row) => press?.Row == row;

    /// <summary>The block being carried to another place in the order, or null.</summary>
    public Carry? Carried =>
        press is { Kind: BlockDragKind.Carry } p
            ? new Carry(
                p.Schedule,
                p.ActionIndex,
                p.To is { } to ? p.Blocks[to.Block] : default,
                p.To,
                ImGui.GetMousePos() - p.At
            )
            : null;

    /// <summary>True while a block is dragged to shift it and hasn't moved from where it was, as at a neighbour.</summary>
    public bool Stuck =>
        press is { Kind: BlockDragKind.Shift or BlockDragKind.ShiftWithRest, Hit.LeftEdge: false } p
        && choreography.Rows.Find(p.Row) is { } row
        && p.ActionIndex < row.Schedule.Blocks.Count
        && Math.Abs(row.Schedule.Blocks[p.ActionIndex].Start - p.Blocks[p.ActionIndex].Start)
            < TimelineLength.SameSeconds;

    /// <summary>Remembers a press on a block of <paramref name="row"/>; nothing changes until the mouse moves.</summary>
    public void Begin(TimelineRow laid, ActorRow row, TimelineHit hit)
    {
        End();
        press = new Press(laid, row, hit, ImGui.GetMousePos());
    }

    /// <summary>Carries on the drag, or ends it once it's let go or can't go on. Call each frame, after drawing its row.</summary>
    public void Continue(bool held, Func<ActionSpan, double> drawnTo)
    {
        if (press is not { } p)
            return;
        hold.Drawn();
        var goesOn = CanGoOn(p);
        if (!held || !goesOn)
        {
            if (goesOn && p is { Picks: true, Kind: null })
                choreography.PickAction(p.Row, p.ActionIndex);
            else if (goesOn)
                Drop(p);
            End();
            return;
        }

        var by = ImGui.GetMousePos() - p.At;
        if (p.Kind is not { } kind)
        {
            if (!BlockDrag.Begins(p.Hit, by))
                return;
            kind = BeginMoving(p, drawnTo);
        }

        if (kind == BlockDragKind.Carry)
        {
            p.To = CarriedTo(p);
            return;
        }

        var end = p.Blocks[p.ActionIndex].End;
        p.Actor = BlockDrag.Moved(p.Laid, p.Schedule, p.ActionIndex, end, kind, by.X, ImGui.GetIO().KeyShift);
        choreography.Edit(p.Row, p.Actor);
    }

    /// <summary>Ends the drag, keeping what it changed.</summary>
    public void End()
    {
        press = null;
        hold.End();
    }

    /// <summary>Begins from the row as it is now, since a field or a measured emote may have changed it since the press; what the drag does.</summary>
    private BlockDragKind BeginMoving(Press p, Func<ActionSpan, double> drawnTo)
    {
        if (p.Picks)
            choreography.SelectAction(p.Row, p.ActionIndex);
        var schedule = choreography.Rows.Find(p.Row)!.Schedule;
        (p.Schedule, p.Actor) = (schedule, schedule.Actor);
        p.Blocks = [.. schedule.Blocks.Select(block => new DrawnBlock(block.Start, drawnTo(block), false))];
        var io = ImGui.GetIO();
        var kind = BlockDrag.KindOf(p.Hit, schedule.Actor.Actions[p.ActionIndex], io.KeyCtrl, io.KeyAlt);
        p.Kind = kind;
        hold.Begin();
        return kind;
    }

    /// <summary>True while the row and the block are there and can be changed and, once dragged, nothing else has changed the actions.</summary>
    private bool CanGoOn(Press p) =>
        choreography.CanEdit
        && !hold.Lost
        && choreography.Rows.Find(p.Row) is { } row
        && (p.Kind is not null || p.Picks ? ReferenceEquals(row.Schedule.Actor, p.Actor) : IsSelected(p));

    /// <summary>True while what was pressed is still selected, as pressing it made it; a key that deletes or undoes changes that.</summary>
    private bool IsSelected(Press p) =>
        choreography.Rows.Selected?.Id == p.Row && choreography.Rows.SelectedAction == p.ActionIndex;

    /// <summary>The place in the order under the mouse, or null where letting go changes nothing.</summary>
    private static TimelineSlot? CarriedTo(Press p) =>
        p.Laid.Slot(p.Blocks, p.ActionIndex, ImGui.GetMousePos().X) is { } slot && slot.Moves(p.ActionIndex)
            ? slot
            : null;

    /// <summary>When the block carried would start in another place in the order.</summary>
    private static double StartAt(Press p, TimelineSlot to)
    {
        var (actor, action) = ActionEditing.Reorder(p.Schedule, p.ActionIndex, to);
        return p.Schedule.With(actor).Blocks[action].Start;
    }

    /// <summary>Puts the block carried where it was carried to.</summary>
    private void Drop(Press p)
    {
        if (p is not { Kind: not null, To: { } to })
            return;
        var (actor, action) = ActionEditing.Reorder(p.Schedule, p.ActionIndex, to);
        choreography.Edit(p.Row, actor, action);
    }

    /// <summary>A block being carried, the block it would go beside, and how far the mouse has gone.</summary>
    public readonly record struct Carry(
        ActorSchedule Schedule,
        int ActionIndex,
        DrawnBlock Beside,
        TimelineSlot? To,
        Vector2 By
    );

    /// <summary>A block as it was when it was pressed, and what its drag has made of the actor.</summary>
    private sealed class Press(TimelineRow laid, ActorRow row, TimelineHit hit, Vector2 at)
    {
        public TimelineRow Laid { get; } = laid;

        public int Row { get; } = row.Id;

        /// <summary>The row's schedule as the drag began.</summary>
        public ActorSchedule Schedule { get; set; } = row.Schedule;

        public int ActionIndex { get; } = row.Schedule.Blocks[hit.Block].ActionIndex;

        /// <summary>Where on the block it was pressed.</summary>
        public TimelineHit Hit { get; } = hit;

        /// <summary>Where the row's blocks were drawn as the drag began.</summary>
        public IReadOnlyList<DrawnBlock> Blocks { get; set; } = [];

        public Vector2 At { get; } = at;

        /// <summary>Whether Ctrl was held at the press, so that letting go without dragging adds the block to the selection or takes it out.</summary>
        public bool Picks { get; } = ImGui.GetIO().KeyCtrl;

        /// <summary>What the drag does, once the mouse has moved far enough.</summary>
        public BlockDragKind? Kind { get; set; }

        /// <summary>Where the block would go in the order if let go of, or null for its own place.</summary>
        public TimelineSlot? To { get; set; }

        /// <summary>The actor as the drag last left it.</summary>
        public Actor Actor { get; set; } = row.Schedule.Actor;
    }
}
