using Vista.Core.Scenes;

namespace Vista.Core.Session;

/// <summary>The scene, the edited track and the selection, as one undo step restores them.</summary>
public readonly record struct EditSnapshot(Scene Scene, Guid Edited, SelectedItems Selection)
{
    /// <summary>True when the step undone or redone to reach this snapshot re-expressed the choreographies against a new anchor, so restoring it keeps the actors where they are in the world.</summary>
    public bool Reanchored { get; init; }
}
