using FFXIVClientStructs.FFXIV.Client.Game.Control;

namespace Vista.Plugin.Choreography;

/// <summary>An actor's hard and soft target and its first look-at params as they were: each param's type and the 16 bytes at 0x10 that hold its target id or point.</summary>
internal sealed record GazeMemory(
    ulong Target,
    ulong SoftTarget,
    CharacterLookAtTargetParam.TargetInfoType[] Types,
    UInt128[] Aims
);
