#if DEBUG
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using Vista.Core.Choreography;
using Vista.Core.Display;

namespace Vista.Plugin.Choreography;

/// <summary>A block or its right edge held by the mouse, from the press until it's let go or can't go on.</summary>
internal sealed class ActionDrag(ChoreographySession choreography)
{
    /// <summary>How far, in pixels, the mouse moves before a press is a drag.</summary>
    private const float BeginsAfter = 4f;

    /// <summary>How near, in pixels, a block snaps to the end of a run.</summary>
    private const float SnapReach = 8f;

    private Press? press;
    private int undrawn;

    /// <summary>The row's place on screen as it was at the press, or null with nothing held.</summary>
    public TimelineRow? Laid => press?.Laid;

    /// <summary>True when a block's right edge is held.</summary>
    public bool OnEdge => press is { OnEdge: true };

    /// <summary>True when the block held is on row <paramref name="row"/>.</summary>
    public bool IsOn(int row) => press?.Row == row;

    /// <summary>Remembers a press on a block of <paramref name="row"/>; nothing changes until the mouse moves.</summary>
    public void Begin(TimelineRow laid, ActorRow row, TimelineHit hit)
    {
        End();
        press = new Press(laid, row, hit, ImGui.GetMousePos().X);
    }

    /// <summary>Carries on the drag, or ends it when it's no longer <paramref name="held"/> or can't go on; <paramref name="drawnTo"/> gives where a block is drawn to. Call each frame, after drawing its row.</summary>
    public void Continue(bool held, Func<ActionSpan, double> drawnTo)
    {
        if (press is not { } p)
            return;
        undrawn = 0;
        if (!held || !CanGoOn(p))
        {
            End();
            return;
        }

        var pixels = ImGui.GetMousePos().X - p.X;
        if (!p.Dragged)
        {
            if (MathF.Abs(pixels) <= BeginsAfter)
                return;
            BeginMoving(p, drawnTo);
        }

        p.Actor = Moved(p, pixels);
        choreography.Edit(p.Row, p.Actor);
    }

    /// <summary>Ends the drag, keeping what it changed.</summary>
    public void End()
    {
        if (press is not { } p)
            return;
        press = null;
        if (!p.Dragged)
            return;
        Plugin.Framework.Update -= EndUndrawn;
        choreography.Dragging = false;
    }

    /// <summary>Begins from the row as it is now, since a field or a measured emote may have changed it since the press.</summary>
    private void BeginMoving(Press p, Func<ActionSpan, double> drawnTo)
    {
        var schedule = choreography.Rows.Find(p.Row)!.Schedule;
        (p.Schedule, p.Actor, p.End) = (schedule, schedule.Actor, drawnTo(schedule.Blocks[p.ActionIndex]));
        p.Dragged = true;
        p.Rest = ImGui.GetIO().KeyCtrl;
        choreography.Dragging = true;
        Plugin.Framework.Update += EndUndrawn;
    }

    /// <summary>Ends a drag whose row has stopped being drawn, since nothing then reports the mouse letting go.</summary>
    private void EndUndrawn(IFramework framework)
    {
        if (++undrawn > ChoreographySession.MostUndrawn)
            End();
    }

    /// <summary>True while the row and the block are there and can be changed and, once dragged, nothing else has changed the actions.</summary>
    private bool CanGoOn(Press p) =>
        choreography.CanEdit
        && (!p.Dragged || choreography.Dragging)
        && choreography.IsHere(p.Row)
        && choreography.Rows.Find(p.Row) is { } row
        && (p.Dragged ? ReferenceEquals(row.Schedule.Actor, p.Actor) : p.ActionIndex < row.Schedule.Blocks.Count);

    /// <summary>The actor with the block or edge moved <paramref name="pixels"/> from the press, and as it was then at none.</summary>
    private static Actor Moved(Press p, float pixels)
    {
        if (pixels == 0f)
            return p.Schedule.Actor;
        var by = p.Laid.Seconds(pixels);
        var free = ImGui.GetIO().KeyShift;
        return p.OnEdge
            ? ActionEditing.Resize(p.Schedule, p.ActionIndex, p.End + by, whole: !free)
            : ActionEditing.Drag(p.Schedule, p.ActionIndex, by, p.Rest, free ? 0.0 : p.Laid.Seconds(SnapReach));
    }

    /// <summary>A block as it was when it was pressed, and what its drag has made of the actor.</summary>
    private sealed class Press(TimelineRow laid, ActorRow row, TimelineHit hit, float x)
    {
        public TimelineRow Laid { get; } = laid;

        public int Row { get; } = row.Id;

        /// <summary>The row's schedule as the drag began.</summary>
        public ActorSchedule Schedule { get; set; } = row.Schedule;

        public int ActionIndex { get; } = row.Schedule.Blocks[hit.Block].ActionIndex;

        public bool OnEdge { get; } = hit.RightEdge;

        /// <summary>Where the block was drawn to as the drag began.</summary>
        public double End { get; set; }

        public float X { get; } = x;

        /// <summary>Whether the mouse has moved far enough since.</summary>
        public bool Dragged { get; set; }

        /// <summary>Whether Ctrl was held as the drag began.</summary>
        public bool Rest { get; set; }

        /// <summary>The actor as the drag last left it.</summary>
        public Actor Actor { get; set; } = row.Schedule.Actor;
    }
}
#endif
