using System.Numerics;
using Vista.Core.Scenes;
using Vista.Core.Tracks;

namespace Vista.Core.Choreography;

/// <summary>Moves a choreography's actors between the scene's anchor and the world.</summary>
public static class ChoreographyPlaces
{
    /// <summary>An actor local to <paramref name="anchor"/> placed in the world: its start and marks moved and turned, and its rotations turned by the yaw.</summary>
    public static ActorEntry ToWorld(ActorEntry local, Anchor anchor) =>
        Convert(local, anchor.ToWorld, rotation => rotation + anchor.Yaw);

    /// <summary>A world actor as seen from <paramref name="anchor"/>.</summary>
    public static ActorEntry ToLocal(ActorEntry world, Anchor anchor) =>
        Convert(world, anchor.ToLocal, rotation => rotation - anchor.Yaw);

    /// <summary>The selected choreography's actors in the world.</summary>
    public static IReadOnlyList<ActorEntry> Entries(Scene scene) =>
        ChoreographyEditing.Selected(scene).Actors.Select(a => ToWorld(a, scene.Anchor)).ToArray();

    /// <summary>The scene with the selected choreography's actors replaced by <paramref name="world"/>, kept relative to the anchor.</summary>
    public static Scene WithActors(Scene scene, IReadOnlyList<ActorEntry> world) =>
        ChoreographyEditing.WithChoreography(
            scene,
            ChoreographyEditing.Selected(scene) with
            {
                Actors = world.Select(a => ToLocal(a, scene.Anchor)).ToArray(),
            }
        );

    /// <summary>The choreographies re-expressed so their actors stay where they are in the world when the anchor goes from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static IReadOnlyList<SceneChoreography> Reanchor(
        IReadOnlyList<SceneChoreography> choreographies,
        Anchor from,
        Anchor to
    ) =>
        choreographies
            .Select(c => c with { Actors = c.Actors.Select(a => ToLocal(ToWorld(a, from), to)).ToArray() })
            .ToArray();

    /// <summary><paramref name="restored"/> with <paramref name="current"/>'s choreographies and their selection; <paramref name="reanchored"/> re-expresses them against the restored anchor so the actors stay where they are.</summary>
    public static Scene WithCurrent(Scene restored, Scene current, bool reanchored = false)
    {
        var choreographies = reanchored
            ? Reanchor(current.Choreographies, current.Anchor, restored.Anchor)
            : current.Choreographies;
        return
            ReferenceEquals(restored.Choreographies, choreographies)
            && restored.SelectedChoreographyId == current.SelectedChoreographyId
            ? restored
            : restored with
            {
                Choreographies = choreographies,
                SelectedChoreographyId = current.SelectedChoreographyId,
            };
    }

    private static ActorEntry Convert(ActorEntry entry, Func<Vector3, Vector3> place, Func<float, float> turn)
    {
        var actor = entry.Actor;
        var actions = actor.Actions.Select(a => Convert(a, place, turn)).ToArray();
        return entry with
        {
            Actor = actor with
            {
                Position = place(actor.Position),
                Rotation = Turning.Wrap(turn(actor.Rotation)),
                Actions = actions,
            },
        };
    }

    private static ActorAction Convert(ActorAction action, Func<Vector3, Vector3> place, Func<float, float> turn)
    {
        var turned = action with { Rotation = action.Rotation is { } r ? Turning.Wrap(turn(r)) : null };
        return turned is MoveAction move ? move with { Mark = place(move.Mark) } : turned;
    }
}
