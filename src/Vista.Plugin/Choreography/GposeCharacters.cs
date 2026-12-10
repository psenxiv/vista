using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Vista.Core.Choreography;
using Vista.Plugin.Game;
using GameControl = FFXIVClientStructs.FFXIV.Client.Game.Control.Control;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Vista.Plugin.Choreography;

/// <summary>GPose's copies of characters: listing them, and the one place that says whether one may be written to. Main thread only.</summary>
internal static unsafe class GposeCharacters
{
    /// <summary>The entity id of an object the server doesn't know, and of no target.</summary>
    public const uint NoEntity = 0xE0000000;

    // Those listed last, by place in the range, so that a name is read again only once another is there.
    private static readonly GposeCharacter?[] listed = new GposeCharacter?[
        CharacterTable.LastGposeIndex - CharacterTable.FirstGposeIndex + 1
    ];

    /// <summary>True for a player or NPC in GPose's range of the object table.</summary>
    private static bool Includes(IGameObject obj) =>
        CharacterTable.InGposeRange(obj) && CharacterTable.IsCharacter(obj);

    /// <summary>Fills <paramref name="into"/> with every character in GPose, in table order, those whose model isn't drawn too; none outside GPose.</summary>
    public static void List(List<SeenCharacter> into)
    {
        into.Clear();
        for (
            var index = CharacterTable.FirstGposeIndex;
            index <= CharacterTable.LastGposeIndex && Plugin.ClientState.IsGPosing;
            index++
        )
        {
            if (At(index) is not { } obj)
                continue;
            var native = (GameObject*)obj.Address;
            if (!native->IsCharacter())
                continue;
            var drawn = native->DrawObject != null;
            into.Add(new SeenCharacter(Listed(obj), drawn, drawn ? Shown((Character*)native).Position : default));
        }
    }

    /// <summary>Where <paramref name="target"/> is and which way it faces; null with why when it can't be moved.</summary>
    public static (Vector3 Position, float Rotation)? Where(GposeCharacter target, out ActorRefusal? refusal)
    {
        var found = TryFind(target, out var character, out var refused);
        refusal = found ? null : refused;
        return found ? Shown(character) : null;
    }

    /// <summary>Where the character is seen to be and which way it faces, which is its model's place when another plugin moved only that. The model must be drawn.</summary>
    private static (Vector3 Position, float Rotation) Shown(Character* character)
    {
        var model = character->DrawObject->Object;
        return SeenPlace.Of(
            character->Position,
            character->Rotation,
            (Vector3)model.Position - Turning.DrawOffset(character->DrawOffset, character->Rotation),
            Turning.FacingOf(model.Rotation)
        );
    }

    /// <summary>Finds <paramref name="actor"/> in the object table now and checks everything that must hold before a write; with <paramref name="anyMode"/>, its mode isn't checked and mustn't be changed unless it's one of ours. The pointer is good only until the caller returns.</summary>
    public static bool TryFind(
        GposeCharacter actor,
        out Character* character,
        out ActorRefusal refusal,
        bool anyMode = false
    )
    {
        character = null;
        refusal = default;
        if (!Plugin.ClientState.IsGPosing)
            refusal = new ActorRefusal(ActorProblem.Missing, "not in GPose", Gone: true);
        else if (At(actor.Index) is not { } obj)
            refusal = new ActorRefusal(ActorProblem.Missing, "there's no actor at its index", Gone: true);
        else if (!Is((GameObject*)obj.Address, actor))
            refusal = new ActorRefusal(ActorProblem.Missing, "another actor is at its index", Gone: true);
        else if (Unwritable((GameObject*)obj.Address, anyMode) is { } why)
            refusal = why;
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
    private static ActorRefusal? Unwritable(GameObject* obj, bool anyMode)
    {
        if (IsLocalPlayer(obj))
            return new ActorRefusal(ActorProblem.Fixed, "it's the local player");
        if (obj->EntityId != NoEntity)
            return new ActorRefusal(ActorProblem.Fixed, "it has entity id", Value: obj->EntityId);
        if (!obj->IsCharacter())
            return new ActorRefusal(ActorProblem.Fixed, "it isn't a character");
        if (obj->DrawObject == null)
            return new ActorRefusal(ActorProblem.NotLoaded, "its model isn't drawn");
        var mode = ((Character*)obj)->Mode;
        return anyMode || Allowed(mode) ? null : new ActorRefusal(ActorProblem.Busy, "it's in mode", Value: (uint)mode);
    }

    /// <summary>True when the object is the local player; with nothing to compare with, it's taken to be.</summary>
    private static bool IsLocalPlayer(GameObject* obj)
    {
        var control = GameControl.Instance();
        return control == null
            || obj == (GameObject*)control->LocalPlayer
            || obj == (GameObject*)GameControl.GetLocalPlayer();
    }

    /// <summary>The object at <paramref name="index"/> when it's an actor there; null otherwise.</summary>
    private static IGameObject? At(int index) =>
        Plugin.ObjectTable[index] is { } obj && obj.ObjectIndex == index && Includes(obj) ? obj : null;

    /// <summary>True when the object is <paramref name="actor"/>, told without making a string.</summary>
    private static bool Is(GameObject* obj, GposeCharacter actor) =>
        obj->ObjectIndex == actor.Index
        && (ObjectKind)obj->ObjectKind == actor.Kind
        && obj->GetGameObjectId().Id == actor.Id
        && obj->BaseId == actor.BaseId
        && WorldIdOf(obj) == actor.WorldId
        && NameOf(obj).SequenceEqual(actor.NameBytes);

    /// <summary>The name the object holds, up to its end or the end of the space for it.</summary>
    private static ReadOnlySpan<byte> NameOf(GameObject* obj)
    {
        ReadOnlySpan<byte> name = obj->Name;
        var end = name.IndexOf((byte)0);
        return end < 0 ? name : name[..end];
    }

    /// <summary>A player's home world, or 0 for anything else.</summary>
    private static ushort WorldIdOf(GameObject* obj) =>
        (ObjectKind)obj->ObjectKind == ObjectKind.Pc && obj->IsCharacter() ? ((Character*)obj)->HomeWorld : (ushort)0;

    /// <summary>The object as it was last listed, or described afresh when it's another.</summary>
    private static GposeCharacter Listed(IGameObject obj)
    {
        ref var known = ref listed[obj.ObjectIndex - CharacterTable.FirstGposeIndex];
        if (known is null || !Is((GameObject*)obj.Address, known))
            known = Describe(obj);
        return known;
    }

    private static GposeCharacter Describe(IGameObject obj) =>
        new(obj.ObjectIndex, obj.Name.TextValue, obj.ObjectKind, obj.GameObjectId, obj.BaseId)
        {
            NameBytes = NameOf((GameObject*)obj.Address).ToArray(),
            WorldId = WorldIdOf((GameObject*)obj.Address),
        };
}
