namespace Vista.Core.Session;

/// <summary>The ranges and defaults of the slate's settings.</summary>
public static class SlateLimits
{
    /// <summary>The shortest count-in, in seconds: only the flash shows.</summary>
    public const int MinCountIn = 0;

    /// <summary>The longest count-in, in seconds.</summary>
    public const int MaxCountIn = 10;

    /// <summary>A new install's count-in, in seconds.</summary>
    public const int DefaultCountIn = 3;

    /// <summary>The shortest flash, in milliseconds.</summary>
    public const int MinFlash = 20;

    /// <summary>The longest flash, in milliseconds.</summary>
    public const int MaxFlash = 1000;

    /// <summary>A new install's flash, in milliseconds.</summary>
    public const int DefaultFlash = 100;

    /// <summary>A count-in in seconds, kept in its range.</summary>
    public static int ClampCountIn(int seconds) => Math.Clamp(seconds, MinCountIn, MaxCountIn);

    /// <summary>A flash length in milliseconds, kept in its range.</summary>
    public static int ClampFlash(int milliseconds) => Math.Clamp(milliseconds, MinFlash, MaxFlash);

    /// <summary>The whole count-in nearest <paramref name="seconds"/>, kept in its range; a value that isn't finite gives <see cref="DefaultCountIn"/>.</summary>
    public static int CountInFrom(float seconds) =>
        float.IsFinite(seconds) ? Round(seconds, MinCountIn, MaxCountIn) : DefaultCountIn;

    /// <summary>The whole flash length nearest <paramref name="milliseconds"/>, kept in its range; a value that isn't finite gives <see cref="DefaultFlash"/>.</summary>
    public static int FlashFrom(float milliseconds) =>
        float.IsFinite(milliseconds) ? Round(milliseconds, MinFlash, MaxFlash) : DefaultFlash;

    private static int Round(float value, int min, int max) =>
        (int)MathF.Round(Math.Clamp(value, min, max), MidpointRounding.AwayFromZero);
}
