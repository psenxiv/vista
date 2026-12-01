namespace Vista.Core.Choreography;

/// <summary>What an actor is doing.</summary>
public enum Activity
{
    Standing,

    /// <summary>Turning on the spot, to the left.</summary>
    TurningLeft,

    /// <summary>Turning on the spot, to the right.</summary>
    TurningRight,
    Walking,
    Running,
    Emoting,
}
