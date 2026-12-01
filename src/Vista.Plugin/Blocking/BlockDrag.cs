#if DEBUG
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using Vista.Core.Blocking;
using Vista.Core.Display;

namespace Vista.Plugin.Blocking;

/// <summary>A block or its right edge held by the mouse, from the press until it's let go or can't go on.</summary>
internal sealed class BlockDrag(BlockingSession blocking)
{
    /// <summary>How far, in pixels, the mouse moves before a press is a drag.</summary>
    private const float BeginsAfter = 4f;

    /// <summary>How near, in pixels, a block snaps to the end of a run.</summary>
    private const float SnapReach = 8f;

    /// <summary>How many framework updates in a row a drag outlives without being drawn.</summary>
    private const int MostUndrawn = 10;

    private Press? press;
    private int undrawn;

    /// <summary>The row's place on screen as it was at the press, or null with nothing held.</summary>
    public BlockRow? Laid => press?.Laid;

    /// <summary>True when a block's right edge is held.</summary>
    public bool OnEdge => press is { OnEdge: true };

    /// <summary>True when the block held is on row <paramref name="row"/>.</summary>
    public bool IsOn(int row) => press?.Row == row;

    /// <summary>Remembers a press on a block of <paramref name="row"/>, drawn until <paramref name="end"/>; nothing changes until the mouse moves.</summary>
    public void Begin(BlockRow laid, BlockingRow row, BlockHit hit, double end)
    {
        End();
        press = new Press(laid, row, hit, end, ImGui.GetMousePos().X);
    }

    /// <summary>Carries on the drag, or ends it when it's no longer <paramref name="held"/> or can't go on. Call each frame, after drawing its row.</summary>
    public void Continue(bool held)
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
        if (!p.Dragged && MathF.Abs(pixels) <= BeginsAfter)
            return;
        if (!p.Dragged)
            BeginMoving(p);
        p.Actor = Moved(p, pixels);
        blocking.Edit(p.Row, p.Actor);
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
        blocking.Dragging = false;
    }

    private void BeginMoving(Press p)
    {
        p.Dragged = true;
        p.Rest = ImGui.GetIO().KeyCtrl;
        blocking.Dragging = true;
        Plugin.Framework.Update += EndUndrawn;
    }

    /// <summary>Ends a drag whose row has stopped being drawn, since nothing then reports the mouse letting go.</summary>
    private void EndUndrawn(IFramework framework)
    {
        if (++undrawn > MostUndrawn)
            End();
    }

    /// <summary>True while the row is there, nothing else has changed its orders, and they can be changed.</summary>
    private bool CanGoOn(Press p) =>
        blocking.CanEdit
        && (!p.Dragged || blocking.Dragging)
        && blocking.Rows.Find(p.Row) is { } row
        && ReferenceEquals(row.Schedule.Actor, p.Actor);

    /// <summary>The actor with the block or edge moved <paramref name="pixels"/> from the press, and as it was then at none.</summary>
    private static Actor Moved(Press p, float pixels)
    {
        if (pixels == 0f)
            return p.Schedule.Actor;
        var by = p.Laid.Seconds(pixels);
        var free = ImGui.GetIO().KeyShift;
        return p.OnEdge
            ? OrderEditing.Resize(p.Schedule, p.Order, p.End + by, whole: !free)
            : OrderEditing.Drag(p.Schedule, p.Order, by, p.Rest, free ? 0.0 : p.Laid.Seconds(SnapReach));
    }

    /// <summary>A block as it was when it was pressed, and what its drag has made of the actor.</summary>
    private sealed class Press(BlockRow laid, BlockingRow row, BlockHit hit, double end, float x)
    {
        public BlockRow Laid { get; } = laid;

        public int Row { get; } = row.Id;

        public ActorSchedule Schedule { get; } = row.Schedule;

        public int Order { get; } = row.Schedule.Blocks[hit.Block].Order;

        public bool OnEdge { get; } = hit.RightEdge;

        /// <summary>Where the block was drawn to.</summary>
        public double End { get; } = end;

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
