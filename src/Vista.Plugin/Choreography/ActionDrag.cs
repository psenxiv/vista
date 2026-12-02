#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Display;

namespace Vista.Plugin.Choreography;

/// <summary>A block or its right edge held by the mouse, from the press until it's let go or can't go on. A block is shifted in time, or with Alt held as it begins carried to another place in the order; its right edge sets an emote's length, and its left edge how much of its start is cut off.</summary>
internal sealed class ActionDrag(ChoreographySession choreography)
{
    /// <summary>How far, in pixels, the mouse moves before a press is a drag.</summary>
    private const float BeginsAfter = 4f;

    /// <summary>How near, in pixels, a block snaps to the end of a run.</summary>
    private const float SnapReach = 8f;

    private readonly DragHold hold = new(choreography);
    private Press? press;

    /// <summary>The row's place on screen as it was at the press, or null with nothing held.</summary>
    public TimelineRow? Laid => press?.Laid;

    /// <summary>True when a block's right or left edge is held.</summary>
    public bool OnEdge => press is { OnEdge: true } or { OnStart: true };

    /// <summary>How far into its emote the block held by its left edge now begins, or null.</summary>
    public double? Skip =>
        press is { Dragged: true, OnStart: true } p
        && choreography.Rows.Find(p.Row) is { } row
        && p.ActionIndex < row.Schedule.Actor.Actions.Count
        && row.Schedule.Actor.Actions[p.ActionIndex] is EmoteAction emote
            ? row.Schedule.SkipOf(emote)
            : null;

    /// <summary>True when the block held is on row <paramref name="row"/>.</summary>
    public bool IsOn(int row) => press?.Row == row;

    /// <summary>The block being carried to another place in the order, or null.</summary>
    public Carry? Carried =>
        press is { Dragged: true, Carries: true } p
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
        press is { Dragged: true, Carries: false, OnEdge: false, OnStart: false } p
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

    /// <summary>Carries on the drag, or ends it when it's no longer <paramref name="held"/> or can't go on; <paramref name="drawnTo"/> gives where a block is drawn to. Call each frame, after drawing its row.</summary>
    public void Continue(bool held, Func<ActionSpan, double> drawnTo)
    {
        if (press is not { } p)
            return;
        hold.Drawn();
        var goesOn = CanGoOn(p);
        if (!held || !goesOn)
        {
            if (goesOn && p is { Picks: true, Dragged: false })
                choreography.PickAction(p.Row, p.ActionIndex);
            else if (goesOn)
                Drop(p);
            End();
            return;
        }

        var by = ImGui.GetMousePos() - p.At;
        if (!p.Dragged)
        {
            if (MathF.Abs(by.X) <= BeginsAfter && (p.OnEdge || p.OnStart || MathF.Abs(by.Y) <= BeginsAfter))
                return;
            BeginMoving(p, drawnTo);
        }

        if (p.Carries)
        {
            p.To = CarriedTo(p);
            return;
        }

        p.Actor = Moved(p, by.X);
        choreography.Edit(p.Row, p.Actor);
    }

    /// <summary>Ends the drag, keeping what it changed.</summary>
    public void End()
    {
        press = null;
        hold.End();
    }

    /// <summary>Begins from the row as it is now, since a field or a measured emote may have changed it since the press.</summary>
    private void BeginMoving(Press p, Func<ActionSpan, double> drawnTo)
    {
        if (p.Picks)
            choreography.SelectAction(p.Row, p.ActionIndex);
        var schedule = choreography.Rows.Find(p.Row)!.Schedule;
        (p.Schedule, p.Actor) = (schedule, schedule.Actor);
        p.Blocks = [.. schedule.Blocks.Select(block => (block.Start, drawnTo(block), false))];
        p.Dragged = true;
        p.Rest = ImGui.GetIO().KeyCtrl;
        p.Carries = !p.OnEdge && !p.OnStart && !p.Rest && ImGui.GetIO().KeyAlt;
        hold.Begin();
    }

    /// <summary>True while the row and the block are there and can be changed and, once dragged, nothing else has changed the actions.</summary>
    private bool CanGoOn(Press p) =>
        choreography.CanEdit
        && !hold.Lost
        && choreography.IsHere(p.Row)
        && choreography.Rows.Find(p.Row) is { } row
        && (p.Dragged ? ReferenceEquals(row.Schedule.Actor, p.Actor) : p.Picks || IsSelected(p));

    /// <summary>True while what was pressed is still selected, as pressing it made it; a key that deletes or undoes changes that.</summary>
    private bool IsSelected(Press p) =>
        choreography.Rows.Selected?.Id == p.Row && choreography.Rows.SelectedAction == p.ActionIndex;

    /// <summary>The place in the order under the mouse, or null where letting go changes nothing.</summary>
    private static TimelineSlot? CarriedTo(Press p) =>
        p.Laid.Slot(p.Blocks, p.ActionIndex, ImGui.GetMousePos().X) is { } slot && slot.Moves(p.ActionIndex)
            ? slot
            : null;

    /// <summary>Puts the block carried where it was carried to.</summary>
    private void Drop(Press p)
    {
        if (p is not { Dragged: true, To: { } to })
            return;
        var (actor, action) = ActionEditing.Reorder(p.Schedule, p.ActionIndex, to);
        choreography.Edit(p.Row, actor, action);
    }

    /// <summary>The actor with the block or edge moved <paramref name="pixels"/> from the press, and as it was then at none.</summary>
    private static Actor Moved(Press p, float pixels)
    {
        if (pixels == 0f)
            return p.Schedule.Actor;
        var by = p.Laid.Seconds(pixels);
        var free = ImGui.GetIO().KeyShift;
        if (p.OnStart && p.Schedule.Actor.Actions[p.ActionIndex] is EmoteAction emote)
            return ActionEditing.SetSkip(p.Schedule, p.ActionIndex, p.Schedule.SkipOf(emote) + by);
        return p.OnEdge
            ? ActionEditing.Resize(p.Schedule, p.ActionIndex, p.Blocks[p.ActionIndex].End + by, whole: !free)
            : ActionEditing.Drag(p.Schedule, p.ActionIndex, by, p.Rest, free ? 0.0 : p.Laid.Seconds(SnapReach));
    }

    /// <summary>A block carried from where <paramref name="Schedule"/> has it, where it would go if that's another place, beside a block drawn at <paramref name="Beside"/>, and how far the mouse has gone.</summary>
    public readonly record struct Carry(
        ActorSchedule Schedule,
        int ActionIndex,
        (double Start, double End, bool Resizable) Beside,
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

        public bool OnEdge { get; } = hit.RightEdge;

        /// <summary>True when the block's left edge is held, which cuts the start off an emote.</summary>
        public bool OnStart { get; } = hit.LeftEdge;

        /// <summary>Where the row's blocks were drawn as the drag began.</summary>
        public IReadOnlyList<(double Start, double End, bool Resizable)> Blocks { get; set; } = [];

        public Vector2 At { get; } = at;

        /// <summary>Whether Ctrl was held at the press, so that letting go without dragging adds the block to the selection or takes it out.</summary>
        public bool Picks { get; } = ImGui.GetIO().KeyCtrl;

        /// <summary>Whether the mouse has moved far enough since.</summary>
        public bool Dragged { get; set; }

        /// <summary>Whether Ctrl was held as the drag began.</summary>
        public bool Rest { get; set; }

        /// <summary>Whether the block is carried, rather than shifted in time.</summary>
        public bool Carries { get; set; }

        /// <summary>Where the block would go in the order if let go of, or null for its own place.</summary>
        public TimelineSlot? To { get; set; }

        /// <summary>The actor as the drag last left it.</summary>
        public Actor Actor { get; set; } = row.Schedule.Actor;
    }
}
#endif
