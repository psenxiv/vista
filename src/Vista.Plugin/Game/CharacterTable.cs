using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using Vista.Core.Choreography;
using Vista.Core.Tracks.Aiming;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Vista.Plugin.Game;

/// <summary>Reads the players and NPCs loaded nearby from the object table.</summary>
internal static unsafe class CharacterTable
{
    /// <summary>The first place in the object table GPose puts its copies of characters in.</summary>
    public const int FirstGposeIndex = 201;

    /// <summary>The last place in the object table GPose puts its copies of characters in.</summary>
    public const int LastGposeIndex = 242;

    /// <summary>Every loaded player and NPC with a name, a player's home world, where its feet are and which way it faces, which in GPose are as it's seen. Main thread only.</summary>
    public static IReadOnlyList<LoadedCharacter> Read()
    {
        var found = new List<LoadedCharacter>();
        foreach (var obj in Plugin.ObjectTable)
        {
            if (!IsCharacter(obj))
                continue;
            // In GPose the originals stay in the table, under the same names as the copies.
            if (Plugin.ClientState.IsGPosing && !InGposeRange(obj))
                continue;
            var name = obj.Name.TextValue;
            if (string.IsNullOrEmpty(name))
                continue;
            var native = (GameObject*)obj.Address;
            var (position, rotation) =
                Plugin.ClientState.IsGPosing && native->DrawObject != null
                    ? Seen(native)
                    : (obj.Position, obj.Rotation);
            found.Add(new LoadedCharacter(name, WorldOf(obj as IPlayerCharacter), position, rotation + MathF.PI));
        }

        return found;
    }

    /// <summary>Where the character is seen to be and which way it faces, which is its model's place when another plugin moved only that. The model must be drawn.</summary>
    public static (Vector3 Position, float Rotation) Seen(GameObject* character)
    {
        var model = character->DrawObject->Object;
        return SeenPlace.Of(
            character->Position,
            character->Rotation,
            (Vector3)model.Position - Turning.DrawOffset(character->DrawOffset, character->Rotation),
            Turning.FacingOf(model.Rotation)
        );
    }

    /// <summary>The character's model when it's a human one, or null when it's another or isn't drawn.</summary>
    public static Human* HumanModel(GameObject* character)
    {
        var model = character->DrawObject;
        return
            model != null
            && model->Object.GetObjectType() == ObjectType.CharacterBase
            && ((CharacterBase*)model)->GetModelType() == CharacterBase.ModelType.Human
            ? (Human*)model
            : null;
    }

#if DEBUG
    /// <summary>The home world's name of the player at <paramref name="index"/> in the object table, as the characters read have it, or null.</summary>
    public static string? WorldAt(int index) => WorldOf(Plugin.ObjectTable[index] as IPlayerCharacter);
#endif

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
