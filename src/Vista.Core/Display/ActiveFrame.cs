using System.Numerics;

namespace Vista.Core.Display;

/// <summary>The part of the screen a shot is framed in, and the masks around it.</summary>
public static class ActiveFrame
{
    public const float MinRatio = 0.25f;

    public const float MaxRatio = 4f;

    public const float DefaultRatio = 2f;

    public const float MinBars = 0f;

    public const float MaxBars = 1000f;

    public const float DefaultBars = 100f;

    /// <summary>The most of the screen's height each bar may take.</summary>
    public const float MaxBarsShare = 0.45f;

    private const float CinemaRatio = 2.39f;

    private const float FlatRatio = 1.85f;

    private const float WideRatio = 16f / 9f;

    private const float TallRatio = 9f / 16f;

    /// <summary>The name a menu shows for <paramref name="choice"/>.</summary>
    public static string Label(AspectChoice choice) =>
        choice switch
        {
            AspectChoice.None => "None",
            AspectChoice.Cinema => "2.39:1",
            AspectChoice.Flat => "1.85:1",
            AspectChoice.Wide => "16:9",
            AspectChoice.Tall => "9:16",
            AspectChoice.CustomRatio => "Custom ratio",
            AspectChoice.CustomBars => "Custom bars",
            _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, null),
        };

    /// <summary><paramref name="choice"/>, or <see cref="AspectChoice.None"/> for a value that isn't a choice.</summary>
    public static AspectChoice Known(AspectChoice choice) => Enum.IsDefined(choice) ? choice : AspectChoice.None;

    /// <summary><paramref name="ratio"/> within range; a value that isn't finite gives <see cref="DefaultRatio"/>.</summary>
    public static float ClampRatio(float ratio) =>
        float.IsFinite(ratio) ? Math.Clamp(ratio, MinRatio, MaxRatio) : DefaultRatio;

    /// <summary><paramref name="bars"/> within range; a value that isn't finite gives <see cref="DefaultBars"/>.</summary>
    public static float ClampBars(float bars) =>
        float.IsFinite(bars) ? Math.Clamp(bars, MinBars, MaxBars) : DefaultBars;

    /// <summary>The frame <paramref name="choice"/> makes on a screen of <paramref name="screen"/> pixels, its edges whole pixels.</summary>
    public static FrameRect Of(AspectChoice choice, float ratio, float bars, Vector2 screen)
    {
        var whole = new FrameRect(Vector2.Zero, screen);
        switch (Known(choice))
        {
            case AspectChoice.Cinema:
                return OfRatio(CinemaRatio, screen);
            case AspectChoice.Flat:
                return OfRatio(FlatRatio, screen);
            case AspectChoice.Wide:
                return OfRatio(WideRatio, screen);
            case AspectChoice.Tall:
                return OfRatio(TallRatio, screen);
            case AspectChoice.CustomRatio:
                return OfRatio(ClampRatio(ratio), screen);
            case AspectChoice.CustomBars:
                var bar = MathF.Min(ClampBars(bars), MaxBarsShare * screen.Y);
                return new FrameRect(new Vector2(0f, Round(bar)), new Vector2(screen.X, Round(screen.Y - bar)));
            default:
                return whole;
        }
    }

    /// <summary>The rectangles of the screen outside <paramref name="frame"/> that have any area, none overlapping.</summary>
    public static IReadOnlyList<FrameRect> Masks(FrameRect frame, Vector2 screen)
    {
        var masks = new List<FrameRect>(4);
        Add(masks, Vector2.Zero, new Vector2(screen.X, frame.Min.Y));
        Add(masks, new Vector2(0f, frame.Max.Y), screen);
        Add(masks, new Vector2(0f, frame.Min.Y), new Vector2(frame.Min.X, frame.Max.Y));
        Add(masks, new Vector2(frame.Max.X, frame.Min.Y), new Vector2(screen.X, frame.Max.Y));
        return masks;
    }

    private static FrameRect OfRatio(float ratio, Vector2 screen)
    {
        var size =
            ratio > screen.X / screen.Y
                ? new Vector2(screen.X, screen.X / ratio)
                : new Vector2(screen.Y * ratio, screen.Y);
        var min = (screen - size) * 0.5f;
        return new FrameRect(Round(min, screen), Round(min + size, screen));
    }

    private static Vector2 Round(Vector2 point, Vector2 screen) =>
        Vector2.Clamp(new Vector2(Round(point.X), Round(point.Y)), Vector2.Zero, screen);

    private static float Round(float value) => MathF.Round(value, MidpointRounding.AwayFromZero);

    private static void Add(List<FrameRect> masks, Vector2 min, Vector2 max)
    {
        if (max.X > min.X && max.Y > min.Y)
            masks.Add(new FrameRect(min, max));
    }
}
