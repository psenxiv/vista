using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Vista.Core.Tracks.Aiming;
#if DEBUG
using Vista.Plugin.Choreography;
#endif

namespace Vista.Plugin.Game;

/// <summary>Reads the players and NPCs loaded nearby from the object table.</summary>
internal static class CharacterTable
{
    /// <summary>Every loaded player and NPC with a name, a player's home world, where its feet are and which way it faces. Main thread only.</summary>
    public static IReadOnlyList<LoadedCharacter> Read()
    {
        var found = new List<LoadedCharacter>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj.ObjectKind is not (ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc))
                continue;
#if DEBUG
            // In GPose the originals stay in the table, under the same names as the copies.
            if (Plugin.ClientState.IsGPosing && !GposeCharacters.Includes(obj))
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

    /// <summary>The player's home world's name, or null for an NPC or a world with no name.</summary>
    internal static string? WorldOf(IPlayerCharacter? player)
    {
        if (player?.HomeWorld.ValueNullable is not { } world)
            return null;
        var name = world.Name.ExtractText();
        return string.IsNullOrEmpty(name) ? null : name;
    }
}
