namespace Vista.Core.Choreography;

/// <summary>The listed rows in their order and which row and action is selected, as the rows are put back.</summary>
public sealed record ChoreographySnapshot(IReadOnlyList<ActorEntry> Actors, int? Row, int? ActionIndex);
