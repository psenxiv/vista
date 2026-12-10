using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;

namespace Vista.Plugin.Choreography;

/// <summary>What an actor was like before the first write, their weapon out or away and the kind of pose and pose the game held for them too, to put back on letting go.</summary>
internal sealed record ActorMemory(
    Vector3 Position,
    float Rotation,
    Vector3 DefaultPosition,
    float DefaultRotation,
    Vector3 DrawOffset,
    Vector3 ModelPosition,
    Quaternion ModelRotation,
    CharacterModes Mode,
    byte ModeParam,
    ushort BaseOverride,
    float OverallSpeed,
    float[] SlotSpeeds,
    ushort Emote,
    bool WeaponDrawn,
    EmoteController.PoseType PoseKind,
    byte PoseState
)
{
    /// <summary>Reads <paramref name="character"/>, with the speeds of its first <paramref name="slots"/> slots.</summary>
    public static unsafe ActorMemory Of(Character* character, int slots) =>
        new(
            character->Position,
            character->Rotation,
            character->DefaultPosition,
            character->DefaultRotation,
            character->DrawOffset,
            character->DrawObject->Object.Position,
            character->DrawObject->Object.Rotation,
            character->Mode,
            character->ModeParam,
            character->Timeline.BaseOverride,
            character->Timeline.OverallSpeed,
            character->Timeline.TimelineSequencer.TimelineSpeeds[..slots].ToArray(),
            character->EmoteController.EmoteId,
            character->IsWeaponDrawn,
            character->EmoteController.CurrentPoseType,
            character->EmoteController.CPoseState
        );

    /// <summary>The state as the log gives it.</summary>
    public string Text =>
        $"position {Position}, rotation {Rotation}, draw offset {DrawOffset}, mode {Mode} {ModeParam}, base {BaseOverride}, "
        + $"overall speed {OverallSpeed}, slot speeds {string.Join('/', SlotSpeeds)}, emote {Emote}, weapon {(WeaponDrawn ? "out" : "away")}, pose {PoseKind} {PoseState}";
}
