#if DEBUG
using System.Numerics;

namespace Vista.Core.SelfTest;

/// <summary>What the game was read to hold for one character in one frame; the facings are in radians, as an actor's rotation.</summary>
public readonly record struct ActorRead(
    Vector3 Position,
    float Rotation,
    Vector3 ModelPosition,
    float ModelFacing,
    Vector3 DrawOffset,
    byte Mode,
    byte ModeParam,
    ushort Timeline
);
#endif
