namespace Vista.Core.Choreography;

/// <summary>The facial expression an actor wears from a point in time, by its Emote row id; 0 is none, the game's own face.</summary>
public sealed record ActorExpression(uint Emote)
{
    /// <summary>No expression: the game's own face.</summary>
    public static readonly ActorExpression None = new(0u);
}
