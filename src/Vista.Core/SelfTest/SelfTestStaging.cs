#if DEBUG
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Session;

namespace Vista.Core.SelfTest;

/// <summary>Fitting the self-test's scene to where its lead stands and who they are.</summary>
public static class SelfTestStaging
{
    /// <summary>In Edit, moves the open test scene to <paramref name="feet"/> with all that's in it and puts both shots on the character called <paramref name="name"/> from <paramref name="world"/>, null for an NPC. Returns why it was refused, or null.</summary>
    public static string? Set(SessionState state, Vector3 feet, string name, string? world)
    {
        if (!Vectors.IsFinite(feet))
            return "where the lead stands isn't a number";
        if (string.IsNullOrWhiteSpace(name))
            return "the lead has no name for the shots to find";
        // The first track last, so that it's the one left being edited, as when the scene is opened.
        return state.Selection.SelectSceneAnchor()
            ?? state.MoveAnchorTo(feet, carry: true)
            ?? Aim(state, SelfTestChecks.FollowTrack, name, world)
            ?? Aim(state, SelfTestChecks.WatchTrack, name, world);
    }

    /// <summary>Every start and mark of <paramref name="scene"/>'s actors in the world, each named as in "Lead's mark 1".</summary>
    public static IReadOnlyList<(string Place, Vector3 At)> Places(Scene scene) =>
        [
            .. ChoreographyPlaces
                .Entries(scene)
                .SelectMany(entry =>
                    entry
                        .Actor.Actions.OfType<MoveAction>()
                        .Select((move, i) => ($"{entry.Actor.Label}'s mark {i + 1}", move.Mark))
                        .Prepend(($"{entry.Actor.Label}'s start", entry.Actor.Position))
                ),
        ];

    private static string? Aim(SessionState state, Guid track, string name, string? world) =>
        state.SwitchTrack(track) ?? state.SetTarget(name, world);
}
#endif
