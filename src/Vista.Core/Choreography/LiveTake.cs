namespace Vista.Core.Choreography;

/// <summary>Where Live's playlist is: on its first frame, held by the slate, paused, finished, being scrubbed, and the seconds through it.</summary>
public readonly record struct LiveTake(
    bool AtStart,
    bool Holding,
    bool Paused,
    bool Finished,
    bool Scrubbing,
    double Head
);
