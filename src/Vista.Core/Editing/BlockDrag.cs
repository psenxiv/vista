using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Display;

namespace Vista.Core.Editing;

/// <summary>A press on a block on the timeline as the mouse moves: when it's a drag, what the drag does, and the actor it makes.</summary>
public static class BlockDrag
{
    /// <summary>How far, in pixels, the mouse moves before a press is a drag.</summary>
    private const float BeginsAfter = 4f;

    /// <summary>How near, in pixels, a block snaps to the end of a run.</summary>
    private const float SnapReach = 8f;

    /// <summary>True once the mouse has gone <paramref name="by"/> from a press on <paramref name="hit"/>, far enough to drag; on an edge, only across counts.</summary>
    public static bool Begins(TimelineHit hit, Vector2 by) =>
        MathF.Abs(by.X) > BeginsAfter || (!hit.RightEdge && !hit.LeftEdge && MathF.Abs(by.Y) > BeginsAfter);

    /// <summary>What a drag of <paramref name="action"/>'s block, begun on <paramref name="hit"/> with Ctrl or Alt held, does.</summary>
    public static BlockDragKind KindOf(TimelineHit hit, ActorAction action, bool ctrl, bool alt) =>
        hit.RightEdge ? BlockDragKind.Resize
        : hit.LeftEdge && action is EmoteAction ? BlockDragKind.Skip
        : ctrl ? BlockDragKind.ShiftWithRest
        : alt && !hit.LeftEdge ? BlockDragKind.Carry
        : BlockDragKind.Shift;

    /// <summary>The actor with block <paramref name="action"/>, drawn to <paramref name="end"/>, dragged <paramref name="pixels"/> along <paramref name="row"/> as <paramref name="kind"/> does, snapping to runs and resizing by whole runs unless <paramref name="free"/>; as it was at none.</summary>
    public static Actor Moved(
        TimelineRow row,
        ActorSchedule schedule,
        int action,
        double end,
        BlockDragKind kind,
        float pixels,
        bool free
    )
    {
        if (pixels == 0f)
            return schedule.Actor;
        var by = row.Seconds(pixels);
        if (kind == BlockDragKind.Skip && schedule.Actor.Actions[action] is EmoteAction emote)
            return ActionEditing.SetSkip(schedule, action, schedule.SkipOf(emote) + by);
        return kind == BlockDragKind.Resize
            ? ActionEditing.Resize(schedule, action, end + by, whole: !free)
            : ActionEditing.Drag(
                schedule,
                action,
                by,
                kind == BlockDragKind.ShiftWithRest,
                free ? 0.0 : row.Seconds(SnapReach)
            );
    }
}
