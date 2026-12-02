using Vista.Core.Choreography;
using Vista.Core.Tracks;
using Choreo = Vista.Core.Choreography.Choreography;

namespace Vista.Core.Scenes;

/// <summary>The tracks being worked on, in Hierarchy order, which are hidden, the playlists and which one is selected, the switchboard, the anchor they hang off, and the choreographies and which one is selected.</summary>
public sealed record Scene(
    IReadOnlyList<Track> Tracks,
    IReadOnlySet<Guid> Hidden,
    IReadOnlyList<Playlist> Playlists,
    Guid SelectedPlaylistId,
    Switchboard Switchboard,
    Anchor Anchor = default,
    bool AnchorPlaced = false
)
{
    /// <summary>The scene's choreographies, in the order they were made.</summary>
    public IReadOnlyList<Choreo> Choreographies { get; init; } = ChoreographyEditing.FirstList;

    /// <summary>The choreography the Timeline shows and edits.</summary>
    public Guid SelectedChoreographyId { get; init; } = ChoreographyEditing.FirstId;
}
