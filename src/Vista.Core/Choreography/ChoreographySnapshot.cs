namespace Vista.Core.Choreography;

/// <summary>The listed rows in their order and which row and action is selected, as one undo step restores them.</summary>
public sealed record ChoreographySnapshot(IReadOnlyList<ActorEntry> Actors, int? Row, int? ActionIndex)
{
    /// <summary>True when both have the same rows with the same starts and actions, whatever is selected.</summary>
    public bool SameActors(ChoreographySnapshot other) =>
        Actors.Count == other.Actors.Count && Actors.Zip(other.Actors).All(p => p.First.SameActions(p.Second));
}
