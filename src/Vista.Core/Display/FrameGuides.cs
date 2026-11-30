using System.Numerics;

namespace Vista.Core.Display;

/// <summary>The lines and mask colour drawn over the active frame.</summary>
public static class FrameGuides
{
    public const float MinThickness = 0.5f;

    public const float MaxThickness = 5f;

    public const float DefaultThickness = 1.5f;

    public const float MinOpacity = 0f;

    public const float MaxOpacity = 1f;

    public const float DefaultOpacity = 0.5f;

    /// <summary>The share of the frame's width and height the action safe area covers.</summary>
    public const float SafeShare = 0.9f;

    /// <summary>The length of each crosshair arm, as a share of the frame's shorter side.</summary>
    public const float CrosshairShare = 0.025f;

    public const float DashLength = 8f;

    public const float DashGap = 6f;

    /// <summary><paramref name="thickness"/> within range; a value that isn't finite gives <see cref="DefaultThickness"/>.</summary>
    public static float ClampThickness(float thickness) =>
        SettingRange.Hold(thickness, MinThickness, MaxThickness, DefaultThickness);

    /// <summary><paramref name="opacity"/> within range; a value that isn't finite gives <see cref="DefaultOpacity"/>.</summary>
    public static float ClampOpacity(float opacity) =>
        SettingRange.Hold(opacity, MinOpacity, MaxOpacity, DefaultOpacity);

    /// <summary><paramref name="opacity"/> as a percentage, as the opacity slider shows it.</summary>
    public static float Percent(float opacity) => opacity * 100f;

    /// <summary>The opacity <paramref name="percent"/> gives, clamped as <see cref="ClampOpacity"/> does.</summary>
    public static float FromPercent(float percent) => ClampOpacity(percent / 100f);

    /// <summary>Every line drawn over <paramref name="frame"/>: its border unless <paramref name="choice"/> is None, then the guides turned on.</summary>
    public static IReadOnlyList<FrameLine> Lines(
        FrameRect frame,
        AspectChoice choice,
        bool thirds,
        bool crosshair,
        bool safeArea
    )
    {
        var lines = new List<FrameLine>();
        if (ActiveFrame.Known(choice) != AspectChoice.None)
            lines.AddRange(Border(frame));
        if (thirds)
            lines.AddRange(Thirds(frame));
        if (crosshair)
            lines.AddRange(Crosshair(frame));
        if (safeArea)
            lines.AddRange(SafeArea(frame));
        return lines;
    }

    /// <summary>Two upright and two level lines at thirds of <paramref name="frame"/>.</summary>
    public static IReadOnlyList<FrameLine> Thirds(FrameRect frame)
    {
        var size = frame.Size;
        var lines = new List<FrameLine>(4);
        for (var i = 1; i <= 2; i++)
        {
            var x = frame.Min.X + size.X * i / 3f;
            lines.Add(new FrameLine(new Vector2(x, frame.Min.Y), new Vector2(x, frame.Max.Y)));
        }

        for (var i = 1; i <= 2; i++)
        {
            var y = frame.Min.Y + size.Y * i / 3f;
            lines.Add(new FrameLine(new Vector2(frame.Min.X, y), new Vector2(frame.Max.X, y)));
        }

        return lines;
    }

    /// <summary>A level and an upright arm pair through the centre of <paramref name="frame"/>.</summary>
    public static IReadOnlyList<FrameLine> Crosshair(FrameRect frame)
    {
        var size = frame.Size;
        var centre = frame.Centre;
        var arm = CrosshairShare * MathF.Min(size.X, size.Y);
        return
        [
            new FrameLine(centre - new Vector2(arm, 0f), centre + new Vector2(arm, 0f)),
            new FrameLine(centre - new Vector2(0f, arm), centre + new Vector2(0f, arm)),
        ];
    }

    /// <summary>The four sides of <paramref name="frame"/>, clockwise from the top left, along its outermost pixels.</summary>
    public static IReadOnlyList<FrameLine> Border(FrameRect frame) =>
        Sides(frame with { Max = frame.Max - Vector2.One });

    /// <summary>The dashes of a rectangle <see cref="SafeShare"/> of <paramref name="frame"/> wide and high, centred in it.</summary>
    public static IReadOnlyList<FrameLine> SafeArea(FrameRect frame)
    {
        var inset = frame.Size * ((1f - SafeShare) * 0.5f);
        var dashes = new List<FrameLine>();
        foreach (var side in Sides(new FrameRect(frame.Min + inset, frame.Max - inset)))
        {
            var span = side.To - side.From;
            var length = span.Length();
            if (length <= 0f)
                continue;

            var direction = span / length;
            for (var start = 0f; start < length; start += DashLength + DashGap)
            {
                var end = MathF.Min(start + DashLength, length);
                dashes.Add(new FrameLine(side.From + direction * start, side.From + direction * end));
            }
        }

        return dashes;
    }

    /// <summary>Black at <paramref name="opacity"/>, as the ABGR colour ImGui takes.</summary>
    public static uint MaskColour(float opacity) =>
        (uint)MathF.Round(ClampOpacity(opacity) * 255f, MidpointRounding.AwayFromZero) << 24;

    private static FrameLine[] Sides(FrameRect frame)
    {
        var topRight = new Vector2(frame.Max.X, frame.Min.Y);
        var bottomLeft = new Vector2(frame.Min.X, frame.Max.Y);
        return
        [
            new FrameLine(frame.Min, topRight),
            new FrameLine(topRight, frame.Max),
            new FrameLine(frame.Max, bottomLeft),
            new FrameLine(bottomLeft, frame.Min),
        ];
    }
}
