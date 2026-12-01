#if DEBUG
using Dalamud.Game.ClientState.Objects.Enums;

namespace Vista.Plugin.Choreography;

/// <summary>What tells one of GPose's characters from another: its table index, name, a player's world, kind, game object id and base id.</summary>
internal sealed record GposeCharacter(int Index, string Name, string? World, ObjectKind Kind, ulong Id, uint BaseId)
{
    /// <summary>The name as the game holds it, compared in the place of the text so that finding the actor makes no string.</summary>
    public required byte[] NameBytes { get; init; }

    /// <summary>A player's home world, or 0.</summary>
    public required ushort WorldId { get; init; }

    /// <summary>True for the same character at the same index, with the name compared as text.</summary>
    public bool Equals(GposeCharacter? other) =>
        other is not null
        && Index == other.Index
        && Kind == other.Kind
        && Id == other.Id
        && BaseId == other.BaseId
        && WorldId == other.WorldId
        && Name == other.Name
        && World == other.World;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Index, Kind, Id, BaseId, WorldId);
}
#endif
