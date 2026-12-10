namespace Vista.Core.Choreography;

/// <summary>Which animation an actor shows: what they do, the emote id while emoting and how far into it the action begins, whether it's the aimed version, when it began, and the kind of seat its version plays on, null standing; it's started afresh when this changes.</summary>
public readonly record struct AnimationKey(
    Activity Activity,
    uint? Emote,
    double Skip,
    bool Aimed,
    double Began,
    SeatKind? Seat
);
