using System.Numerics;
using Vista.Core.Session;

namespace Vista.Core.Display;

/// <summary>Where the slate's number goes, and the colour of its flashes.</summary>
public static class SlateDisplay
{
    /// <summary>The number's height, as a share of the frame's shorter side.</summary>
    public const float NumberShare = 0.25f;

    private const uint Opaque = 0xFF000000;

    /// <summary>The scale and top left that draw a number centred in <paramref name="frame"/> at its height; unscaled, it is <paramref name="width"/> wide and its digits run from <paramref name="top"/> to <paramref name="bottom"/> below its top left.</summary>
    public static (float Scale, Vector2 At) PlaceNumber(FrameRect frame, float width, float top, float bottom)
    {
        var scale = NumberShare * MathF.Min(frame.Size.X, frame.Size.Y) / (bottom - top);
        return (scale, frame.Centre - new Vector2(width, top + bottom) * (scale * 0.5f));
    }

    /// <summary>The solid ABGR colour filling the screen in <paramref name="phase"/>, or null when none does.</summary>
    public static uint? Flash(SlatePhase phase, uint start, uint end) =>
        phase switch
        {
            SlatePhase.StartFlash => start | Opaque,
            SlatePhase.EndFlash => end | Opaque,
            _ => null,
        };
}
