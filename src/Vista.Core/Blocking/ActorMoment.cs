using System.Numerics;

namespace Vista.Core.Blocking;

/// <summary>An actor at one time: where, which way (within (−π, π]), doing what, the emote while emoting, when the animation showing began, the index of the order under way, null between orders, the seconds into the animation at its own speed, and how many times its own speed it plays at.</summary>
public readonly record struct ActorMoment(
    Vector3 Position,
    float Rotation,
    Activity Activity,
    EmoteOrder? Emote,
    double Began,
    int? Order,
    double Into,
    float Pace
);
