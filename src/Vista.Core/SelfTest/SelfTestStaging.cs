#if DEBUG
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Session;

namespace Vista.Core.SelfTest;

/// <summary>Fitting the self-test's scenes to where the lead stands and who they are.</summary>
public static class SelfTestStaging
{
    private const string NoFeet = "where the lead stands isn't a number";

    /// <summary>In Edit, moves the open test scene to <paramref name="feet"/> with all that's in it and puts both shots on the character called <paramref name="name"/> from <paramref name="world"/>, null for an NPC. Returns why it was refused, or null.</summary>
    public static string? Set(SessionState state, Vector3 feet, string name, string? world)
    {
        if (!Vectors.IsFinite(feet))
            return NoFeet;
        if (string.IsNullOrWhiteSpace(name))
            return "the lead has no name for the shots to find";
        // The first track last, so that it's the one left being edited, as when the scene is opened.
        return state.Selection.SelectSceneAnchor()
            ?? state.MoveAnchorTo(feet, carry: true)
            ?? Aim(state, SelfTestChecks.FollowTrack, name, world)
            ?? Aim(state, SelfTestChecks.WatchTrack, name, world);
    }

    /// <summary>In Edit, moves the open camera regression scene over <paramref name="feet"/> with all that's in it, clear of the ground. Returns why it was refused, or null.</summary>
    public static string? SetRegression(SessionState state, Vector3 feet)
    {
        if (!Vectors.IsFinite(feet))
            return NoFeet;
        var refusal =
            state.Selection.SelectSceneAnchor()
            ?? state.MoveAnchorTo(feet + (Vector3.UnitY * SelfTestChecks.RegressionHeight), carry: true);
        // Nothing selected, as when the scene is opened.
        state.Selection.Clear();
        return refusal;
    }

    /// <summary>Every start and mark of the test scene once its anchor is at <paramref name="feet"/>, each named as in "Lead's mark 1".</summary>
    public static IReadOnlyList<(string Place, Vector3 At)> Places(Vector3 feet) =>
        [
            ("Lead's start", feet + SelfTestChecks.LeadStart),
            .. SelfTestChecks.LeadMarks.Select((mark, i) => ($"Lead's mark {i + 1}", feet + mark)),
            ("Partner's start", feet + SelfTestChecks.PartnerStart),
        ];

    private static string? Aim(SessionState state, Guid track, string name, string? world) =>
        state.SwitchTrack(track) ?? state.SetTarget(name, world);
}
#endif
