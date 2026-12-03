namespace Vista.Core.Tracks.Effects;

/// <summary>How much Handheld and Shake a point applies from there until the next point, each 0 (off) to 1.</summary>
public sealed record CameraEffects(float Handheld, float Shake)
{
    /// <summary>No effects.</summary>
    public static CameraEffects None { get; } = new(0f, 0f);

    /// <summary>Whether either amount is above zero.</summary>
    public bool Any => Handheld > 0f || Shake > 0f;
}
