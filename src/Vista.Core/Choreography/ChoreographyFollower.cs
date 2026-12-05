using Vista.Core.Session;
using Vista.Core.Tracks;

namespace Vista.Core.Choreography;

/// <summary>Keeps the Timeline's rows and the scene's selected choreography in step: writes changed rows into it, or says when they must be read from it.</summary>
public sealed class ChoreographyFollower
{
    // The scene's choreographies, selection, anchor and loads, and the rows' version, as the rows were last written into the scene or read from it.
    private IReadOnlyList<SceneChoreography>? choreographies;
    private Guid selected;
    private Anchor anchor;
    private int loads;
    private int version;

    /// <summary>Writes changed rows into the scene once the Timeline has <paramref name="opened"/>, unless the mode or a live edit of the scene refuses it, ending a point's link to the camera first; says how they must be read from it instead when it was loaded, another choreography selected, its anchor moved or its choreographies changed since.</summary>
    public FollowOutcome Follow(SessionState state, ActorRows rows, bool opened)
    {
        var scene = state.Scene;
        if (state.SceneLoads != loads)
            return FollowOutcome.Load;
        if (scene.SelectedChoreographyId != selected)
            return FollowOutcome.Switch;
        // Rows changed against an anchor that's gone would undo its move if written, so the scene wins.
        if (scene.Anchor != anchor)
            return FollowOutcome.Reload;
        // Read after writing, which replaces the scene.
        Write(state, rows, opened);
        return ReferenceEquals(state.Scene.Choreographies, choreographies)
            ? FollowOutcome.InStep
            : FollowOutcome.Reload;
    }

    /// <summary>True when another scene was loaded or another choreography selected since the rows were last followed.</summary>
    public bool Switched(SessionState state) =>
        state.SceneLoads != loads || state.Scene.SelectedChoreographyId != selected;

    /// <summary>Notes the scene and the rows as being in step.</summary>
    public void Followed(SessionState state, ActorRows rows)
    {
        var scene = state.Scene;
        choreographies = scene.Choreographies;
        selected = scene.SelectedChoreographyId;
        anchor = scene.Anchor;
        loads = state.SceneLoads;
        version = rows.Version;
    }

    private void Write(SessionState state, ActorRows rows, bool opened)
    {
        if (!opened || rows.Version == version || state.ChoreographyRefusal is not null)
            return;
        // A link can last minutes, so changed rows end it rather than wait for it.
        state.Unlink();
        if (state.LiveEditing)
            return;
        if (state.SetChoreographyActors(rows.Snapshot().Actors) is null)
            Followed(state, rows);
    }
}
