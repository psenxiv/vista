using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>An actor at one time: where, which way (within (−π, π]), doing what, the emote while emoting, when the animation showing began, the index of the action under way, null between actions, the seconds into the animation at its own speed, and how many times its own speed it plays at.</summary>
public readonly record struct ActorMoment(
    Vector3 Position,
    float Rotation,
    Activity Activity,
    EmoteAction? Emote,
    double Began,
    int? ActionIndex,
    double Into,
    float Pace
);
