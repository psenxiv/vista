#if DEBUG
using Dalamud.Game.ClientState.Objects.Enums;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>What tells one of GPose's characters from another: its table index, name, a player's world, kind, game object id and base id.</summary>
internal sealed record GposeCharacter(int Index, string Name, ObjectKind Kind, ulong Id, uint BaseId)
{
    /// <summary>The name as the game holds it, compared in the place of the text so that finding the actor makes no string.</summary>
    public required byte[] NameBytes { get; init; }

    /// <summary>A player's home world, or 0.</summary>
    public required ushort WorldId { get; init; }

    /// <summary>Who they are, in the territory the player is in, with their race not known.</summary>
    public ActorCharacter Who() => new(Name, WorldId, KindOf(Kind), 0, Index, Plugin.ClientState.TerritoryType);

    /// <summary>True for the same character at the same index, with the name compared as text.</summary>
    public bool Equals(GposeCharacter? other) =>
        other is not null
        && Index == other.Index
        && Kind == other.Kind
        && Id == other.Id
        && BaseId == other.BaseId
        && WorldId == other.WorldId
        && Name == other.Name;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Index, Kind, Id, BaseId, WorldId);

    private static CharacterKind KindOf(ObjectKind kind) =>
        kind switch
        {
            ObjectKind.Pc => CharacterKind.Player,
            ObjectKind.BattleNpc => CharacterKind.BattleNpc,
            _ => CharacterKind.EventNpc,
        };
}
#endif
