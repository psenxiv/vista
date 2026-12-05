namespace Vista.Core.Tracks.Effects;

/// <summary>How much Handheld, Shake and Walk a point applies from there until the next point, each 0 (off) to 1, and Walk's pace in steps a second.</summary>
public sealed record CameraEffects(float Handheld, float Shake, float Walk = 0f, float Pace = CameraEffects.DefaultPace)
{
    /// <summary>Walk's pace until it's changed, in steps a second.</summary>
    public const float DefaultPace = 1.8f;

    /// <summary>The slowest pace, in steps a second.</summary>
    public const float MinPace = 0.1f;

    /// <summary>The fastest pace, in steps a second.</summary>
    public const float MaxPace = 3f;

    /// <summary>No effects.</summary>
    public static CameraEffects None { get; } = new(0f, 0f);

    /// <summary>Whether any amount is above zero; a pace alone sets nothing.</summary>
    public bool Any => Handheld > 0f || Shake > 0f || Walk > 0f;
}
