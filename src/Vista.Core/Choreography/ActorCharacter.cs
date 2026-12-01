namespace Vista.Core.Choreography;

/// <summary>Who a row's actor is: their name, a player's home world or 0, their kind, their race code (101 and so on) or 0 when unknown, the table index they were last at, and the territory their actions were made in.</summary>
public sealed record ActorCharacter(string Name, ushort World, CharacterKind Kind, int Race, int Index, uint Territory);
