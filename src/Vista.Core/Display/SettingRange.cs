namespace Vista.Core.Display;

/// <summary>Keeping a saved setting in its range.</summary>
public static class SettingRange
{
    /// <summary><paramref name="value"/> held from <paramref name="min"/> to <paramref name="max"/>, or <paramref name="otherwise"/> when it isn't finite.</summary>
    public static float Hold(float value, float min, float max, float otherwise) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : otherwise;
}
