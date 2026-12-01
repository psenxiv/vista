#if DEBUG
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Vista.Plugin.Game;
using GameControl = FFXIVClientStructs.FFXIV.Client.Game.Control.Control;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Vista.Plugin.Blocking;

/// <summary>GPose's copies of characters: listing them, and the one place that says whether one may be written to. Main thread only.</summary>
internal static unsafe class GposeActors
{
    /// <summary>The entity id of an object the server doesn't know, and of no target.</summary>
    public const uint NoEntity = 0xE0000000;

    private const int FirstIndex = 201;
    private const int LastIndex = 242;

    /// <summary>True for a player or NPC in GPose's range of the object table.</summary>
    public static bool Includes(IGameObject obj) =>
        obj.ObjectIndex is >= FirstIndex and <= LastIndex
        && obj.ObjectKind is ObjectKind.Pc or ObjectKind.BattleNpc or ObjectKind.EventNpc;

    /// <summary>The actors in GPose whose model is drawn, in table order; none outside GPose.</summary>
    public static IReadOnlyList<GposeActor> List()
    {
        var found = new List<GposeActor>();
        for (var index = FirstIndex; index <= LastIndex && Plugin.ClientState.IsGPosing; index++)
        {
            if (At(index) is not { } obj)
                continue;
            var native = (GameObject*)obj.Address;
            if (native->IsCharacter() && native->DrawObject != null)
                found.Add(Describe(obj));
        }

        return found;
    }

    /// <summary>Finds <paramref name="actor"/> in the object table now and checks everything that must hold before a write; with <paramref name="anyMode"/>, its mode isn't checked and mustn't be changed unless it's one of ours. The pointer is good only until the caller returns.</summary>
    public static bool TryFind(
        GposeActor actor,
        out Character* character,
        out ActorRefusal refusal,
        bool anyMode = false
    )
    {
        character = null;
        refusal = default;
        if (!Plugin.ClientState.IsGPosing)
            refusal = new ActorRefusal("not in GPose", Gone: true);
        else if (At(actor.Index) is not { } obj)
            refusal = new ActorRefusal($"there's no actor at index {actor.Index}", Gone: true);
        else if (Describe(obj) != actor)
            refusal = new ActorRefusal($"another actor is at index {actor.Index}", Gone: true);
        else if (Unwritable((GameObject*)obj.Address, anyMode) is { } why)
            refusal = new ActorRefusal(why, Gone: false);
        else
            character = (Character*)obj.Address;
        return character != null;
    }

    /// <summary>The modes a character must be in for its animation to be changed.</summary>
    public static bool Allowed(CharacterModes mode) =>
        mode
            is CharacterModes.Normal
                or CharacterModes.EmoteLoop
                or CharacterModes.AnimLock
                or CharacterModes.InPositionLoop;

    /// <summary>Why the object can't be written to now, or null.</summary>
    private static string? Unwritable(GameObject* obj, bool anyMode)
    {
        if (IsLocalPlayer(obj))
            return "it's the local player";
        if (obj->EntityId != NoEntity)
            return $"it has entity id {obj->EntityId:X}";
        if (!obj->IsCharacter())
            return "it isn't a character";
        if (obj->DrawObject == null)
            return "its model isn't drawn";
        var mode = ((Character*)obj)->Mode;
        return anyMode || Allowed(mode) ? null : $"it's in mode {mode}";
    }

    /// <summary>True when the object is the local player; with nothing to compare with, it's taken to be.</summary>
    public static bool IsLocalPlayer(GameObject* obj)
    {
        var control = GameControl.Instance();
        return control == null
            || obj == (GameObject*)control->LocalPlayer
            || obj == (GameObject*)GameControl.GetLocalPlayer();
    }

    /// <summary>The object at <paramref name="index"/> when it's an actor there; null otherwise.</summary>
    private static IGameObject? At(int index) =>
        Plugin.ObjectTable[index] is { } obj && obj.ObjectIndex == index && Includes(obj) ? obj : null;

    private static GposeActor Describe(IGameObject obj) =>
        new(
            obj.ObjectIndex,
            obj.Name.TextValue,
            CharacterTable.WorldOf(obj as IPlayerCharacter),
            obj.ObjectKind,
            obj.GameObjectId,
            obj.BaseId
        );
}
#endif
