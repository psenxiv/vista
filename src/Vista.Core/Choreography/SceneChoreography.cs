namespace Vista.Core.Choreography;

/// <summary>A named set of actors and their actions, relative to the scene's anchor, and the playlist it follows, if any.</summary>
public sealed record SceneChoreography(Guid Id, string Name, Guid? PlaylistId, IReadOnlyList<ActorEntry> Actors);
