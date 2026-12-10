namespace Vista.Core.Choreography;

/// <summary>Which row of an actor's flags a flag is on.</summary>
public enum FlagLane
{
    /// <summary>Who the actor looks at.</summary>
    Target,

    /// <summary>The actor's facial expression.</summary>
    Expression,

    /// <summary>Whether the actor is seated, and how.</summary>
    Sitting,
}
