using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace Vista.Plugin.Choreography;

/// <summary>An actor's hard and soft target and where its head and eyes look: reading, setting and putting them back.</summary>
internal static unsafe class ActorGaze
{
    /// <summary>The head's look-at param, the first turned to a point.</summary>
    private const int Head = 1;

    /// <summary>The eyes' look-at param, the last turned to a point.</summary>
    private const int Eyes = 2;

    /// <summary>Where a look-at param keeps its point, in bytes: FFXIVClientStructs has it private, sharing the place with the target id.</summary>
    private const int PointAt = 0x10;

    /// <summary>The start of CharacterLookAtController's function that hands one look-at param a target, which FFXIVClientStructs doesn't name.</summary>
    private const string SetTargetSignature =
        "40 53 56 57 41 56 48 81 EC 38 01 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 88 00 00 00 8B 81 64 0B 00 00 49 8B F1";

    // The head only turns for a target handed over by this; one written straight into the params is ignored.
    private static readonly delegate* unmanaged<
        CharacterLookAtController*,
        CharacterLookAtTargetParam*,
        uint,
        nint,
        byte> SetTarget = FindSetTarget();

    /// <summary>The hard and soft target as they are.</summary>
    public static GazeMemory Read(Character* character) => new(character->TargetId.Id, character->SoftTargetId.Id);

    /// <summary>Sets the hard target to the object with <paramref name="id"/> and clears the soft target, where they aren't; true when either changed.</summary>
    /// <remarks>The game keeps a soft target that matches the hard target as none, so setting both to one id never holds.</remarks>
    public static bool Target(Character* character, ulong id) => Target(character, id, GposeCharacters.NoEntity);

    /// <summary>Turns the head and eyes to <paramref name="point"/>.</summary>
    public static void Look(Character* character, Vector3 point)
    {
        var target = new CharacterLookAtTargetParam { Type = CharacterLookAtTargetParam.TargetInfoType.Unk3 };
        *(Vector3*)((byte*)&target + PointAt) = point;
        Hand(character, &target);
    }

    /// <summary>Turns the head and eyes back from a point, as the game does when they look at no one.</summary>
    public static void LookAway(Character* character)
    {
        var target = new CharacterLookAtTargetParam
        {
            Type = CharacterLookAtTargetParam.TargetInfoType.GameObjectId,
            TargetId = GposeCharacters.NoEntity,
        };
        Hand(character, &target);
    }

    /// <summary>Puts the hard and soft target back as <paramref name="was"/> has them.</summary>
    public static void PutBack(Character* character, GazeMemory was) => Target(character, was.Target, was.SoftTarget);

    private static void Hand(Character* character, CharacterLookAtTargetParam* target)
    {
        if (SetTarget == null)
            return;
        var controller = &character->LookAt.Controller;
        for (var param = Head; param <= Eyes && param < controller->ParamCount; param++)
            SetTarget(controller, target, (uint)param, 0);
    }

    private static bool Target(Character* character, ulong hard, ulong soft)
    {
        var changed = false;
        if (!Holds(character->TargetId, hard))
        {
            character->SetTargetId(hard);
            changed = true;
        }

        if (!Holds(character->SoftTargetId, soft))
        {
            character->SetSoftTargetId(soft);
            changed = true;
        }

        return changed;
    }

    /// <summary>True when <paramref name="now"/> already is <paramref name="wanted"/>; no target is read back as its entity id or as 0, with whatever type, so setting it again each frame doesn't reset the head's look-at.</summary>
    private static bool Holds(GameObjectId now, ulong wanted) =>
        now.Id == wanted || (wanted == GposeCharacters.NoEntity && now.ObjectId is GposeCharacters.NoEntity or 0);

    private static delegate* unmanaged<
        CharacterLookAtController*,
        CharacterLookAtTargetParam*,
        uint,
        nint,
        byte> FindSetTarget()
    {
        try
        {
            return (delegate* unmanaged<CharacterLookAtController*, CharacterLookAtTargetParam*, uint, nint, byte>)
                Plugin.SigScanner.ScanText(SetTargetSignature);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(
                "[actors] look-at function not found, so actors can't look at the camera: {Message}",
                ex.Message
            );
            return null;
        }
    }
}
