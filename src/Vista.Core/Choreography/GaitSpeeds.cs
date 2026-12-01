namespace Vista.Core.Choreography;

/// <summary>How fast each gait covers level ground, in yalms a second, above 0.</summary>
public readonly record struct GaitSpeeds(float Walk, float Run)
{
    /// <summary>The speeds at which the game's own walk and run look right.</summary>
    public static GaitSpeeds Default { get; } = new(2f, 6.3f);

    /// <summary>How fast <paramref name="gait"/> is.</summary>
    public float Of(Gait gait) => gait == Gait.Run ? Run : Walk;
}
