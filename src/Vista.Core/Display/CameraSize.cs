namespace Vista.Core.Display;

/// <summary>The size range of the camera drawn at each point, as its depth in yalms.</summary>
public static class CameraSize
{
    public const float Min = 0.25f;

    public const float Max = 4f;

    /// <summary>The depth cameras start at.</summary>
    public const float Default = 1f;

    /// <summary><paramref name="size"/> within range; a value that isn't finite gives <see cref="Default"/>.</summary>
    public static float Clamp(float size) => SettingRange.Hold(size, Min, Max, Default);

    /// <summary><paramref name="size"/> as a percentage of <see cref="Default"/>, as the size slider shows it.</summary>
    public static float Percent(float size) => Units.ToPercent(size / Default);

    /// <summary>The size <paramref name="percent"/> of <see cref="Default"/> gives, clamped as <see cref="Clamp"/> does.</summary>
    public static float FromPercent(float percent) => Clamp(Units.FromPercent(percent) * Default);
}
