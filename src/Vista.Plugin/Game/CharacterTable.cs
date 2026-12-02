using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Vista.Core.Tracks.Aiming;

namespace Vista.Plugin.Game;

/// <summary>Reads the players and NPCs loaded nearby from the object table.</summary>
internal static class CharacterTable
{
    /// <summary>The first place in the object table GPose puts its copies of characters in.</summary>
    public const int FirstGposeIndex = 201;

    /// <summary>The last place in the object table GPose puts its copies of characters in.</summary>
    public const int LastGposeIndex = 242;

    /// <summary>Every loaded player and NPC with a name, a player's home world, where its feet are and which way it faces. Main thread only.</summary>
    public static IReadOnlyList<LoadedCharacter> Read()
    {
        var found = new List<LoadedCharacter>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (!IsCharacter(obj))
                continue;
#if DEBUG
            // In GPose the originals stay in the table, under the same names as the copies.
            if (Plugin.ClientState.IsGPosing && !InGposeRange(obj))
                continue;
#endif
            var name = obj.Name.TextValue;
            if (string.IsNullOrEmpty(name))
                continue;
            found.Add(
                new LoadedCharacter(name, WorldOf(obj as IPlayerCharacter), obj.Position, obj.Rotation + MathF.PI)
            );
        }

        return found;
    }

    /// <summary>True for a player or an NPC.</summary>
    public static bool IsCharacter(IGameObject obj) =>
        obj.ObjectKind is ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc;

    /// <summary>True for an object in the places GPose puts its copies of characters in.</summary>
    public static bool InGposeRange(IGameObject obj) => obj.ObjectIndex is >= FirstGposeIndex and <= LastGposeIndex;

    /// <summary>The player's home world's name, or null for an NPC or a world with no name.</summary>
    private static string? WorldOf(IPlayerCharacter? player)
    {
        if (player?.HomeWorld.ValueNullable is not { } world)
            return null;
        var name = world.Name.ExtractText();
        return string.IsNullOrEmpty(name) ? null : name;
    }
}
