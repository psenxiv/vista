namespace Vista.Core.Choreography;

/// <summary>Who a row's actor is: their name, a player's home world or 0, their kind, their race code (101 and so on) or 0 when unknown, and the table index they were last at.</summary>
public sealed record ActorCharacter(string Name, ushort World, CharacterKind Kind, int Race, int Index)
{
    /// <summary>The name shown for them when they have no label: their own, or their table index when they have none.</summary>
    public string DefaultName => Name.Length > 0 ? Name : $"Character {Index}";

    /// <summary>True when <paramref name="other"/> has the same name, world and kind.</summary>
    public bool Resembles(ActorCharacter other) => Name == other.Name && World == other.World && Kind == other.Kind;
}
