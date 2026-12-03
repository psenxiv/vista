namespace Vista.Core.Choreography;

/// <summary>What an actor looks at from a point in time.</summary>
public abstract record ActorTarget
{
    /// <summary>Looks at nobody.</summary>
    public static readonly TargetNobody Nobody = new();

    /// <summary>Looks at the camera.</summary>
    public static readonly TargetCamera Camera = new();
}
