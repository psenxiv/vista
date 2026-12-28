namespace Vista.Core.Choreography;

/// <summary>What changing how an actor is seated from a time did.</summary>
public enum SeatOutcome
{
    /// <summary>Nothing: there was no one to seat then, or they were seated so already.</summary>
    Unchanged,

    /// <summary>Seated them and left what's selected alone, since it had changed.</summary>
    Seated,

    /// <summary>Seated them and selected the flag that does.</summary>
    Selected,
}
