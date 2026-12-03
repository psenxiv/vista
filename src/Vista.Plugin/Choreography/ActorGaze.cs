using System.Numerics;
using System.Runtime.CompilerServices;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace Vista.Plugin.Choreography;

/// <summary>An actor's hard and soft target and its torso, head and eyes look-at: reading, writing and putting them back.</summary>
internal static unsafe class ActorGaze
{
    /// <summary>How many look-at params are saved and put back: torso, head and eyes.</summary>
    private const int Saved = 3;

    /// <summary>The first of the look-at params pointed at a point, the head; the eyes follow it.</summary>
    private const int Head = 1;

    /// <summary>Where a look-at param keeps its point, in bytes: FFXIVClientStructs has it private, sharing the place with the target id.</summary>
    private const int PointAt = 0x10;

    /// <summary>The targets and look-at params as they are.</summary>
    public static GazeMemory Read(Character* character)
    {
        var count = Count(character);
        var types = new CharacterLookAtTargetParam.TargetInfoType[count];
        var aims = new UInt128[count];
        for (var i = 0; i < count; i++)
        {
            var param = Param(character, i);
            types[i] = param->Type;
            aims[i] = *(UInt128*)((byte*)param + PointAt);
        }

        return new GazeMemory(character->TargetId.Id, character->SoftTargetId.Id, types, aims);
    }

    /// <summary>Sets the hard and soft target to the object with <paramref name="id"/> where they aren't; true when either changed.</summary>
    public static bool Target(Character* character, ulong id) => Target(character, id, id);

    /// <summary>Points the head and eyes at <paramref name="point"/>.</summary>
    public static void Look(Character* character, Vector3 point)
    {
        for (var i = Head; i < Count(character); i++)
        {
            var param = Param(character, i);
            param->Type = CharacterLookAtTargetParam.TargetInfoType.Unk3;
            *(Vector3*)((byte*)param + PointAt) = point;
        }
    }

    /// <summary>The head's look-at as the game has it now: its type and the point it holds, and how many params there are.</summary>
    public static (CharacterLookAtTargetParam.TargetInfoType Type, Vector3 Point, int Count) HeadLook(
        Character* character
    )
    {
        var count = character->LookAt.Controller.ParamCount;
        if (Count(character) <= Head)
            return (default, default, count);
        var param = Param(character, Head);
        return (param->Type, *(Vector3*)((byte*)param + PointAt), count);
    }

    /// <summary>Puts the head and eyes' look-at back as <paramref name="was"/> has it.</summary>
    public static void LookAsBefore(Character* character, GazeMemory was) => PutBack(character, was, Head);

    /// <summary>Puts the hard and soft target back as <paramref name="was"/> has them, then the look-at params.</summary>
    public static void PutBack(Character* character, GazeMemory was)
    {
        Target(character, was.Target, was.SoftTarget);
        PutBack(character, was, 0);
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

    private static void PutBack(Character* character, GazeMemory was, int from)
    {
        var count = Math.Min(Count(character), was.Types.Length);
        for (var i = from; i < count; i++)
        {
            var param = Param(character, i);
            param->Type = was.Types[i];
            *(UInt128*)((byte*)param + PointAt) = was.Aims[i];
        }
    }

    /// <summary>How many of the saved look-at params the character has.</summary>
    private static int Count(Character* character) => Math.Clamp(character->LookAt.Controller.ParamCount, 0, Saved);

    private static CharacterLookAtTargetParam* Param(Character* character, int index) =>
        (CharacterLookAtTargetParam*)Unsafe.AsPointer(ref character->LookAt.Controller.Params[index].TargetParam);
}
