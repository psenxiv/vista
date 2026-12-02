using System.Numerics;
using Vista.Core.Choreography;

namespace Vista.Core.Editing;

/// <summary>Where the actors' gizmo goes, the rotation its ring shows, and whether it has arrows.</summary>
public readonly record struct ActorHandle(Vector3 Position, float Rotation, bool Moves)
{
    /// <summary>The gizmo on <paramref name="schedule"/>'s action <paramref name="selected"/>: a move's mark, or where an emote is done; or on the start with none.</summary>
    public static ActorHandle Of(ActorSchedule schedule, int? selected)
    {
        if (selected is not { } action)
            return new ActorHandle(schedule.Actor.Position, schedule.Actor.Rotation, Moves: true);
        var turned = schedule.Turned(action);
        var rotation = schedule.Actor.Actions[action].Rotation ?? turned.Rotation;
        return schedule.Actor.Actions[action] is MoveAction move
            ? new ActorHandle(move.Mark, rotation, Moves: true)
            : new ActorHandle(turned.Position, rotation, Moves: false);
    }
}
