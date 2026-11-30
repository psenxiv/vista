using System.Numerics;

namespace Vista.Core.Display;

/// <summary>A rectangle on the screen, in pixels from its top left.</summary>
public readonly record struct FrameRect(Vector2 Min, Vector2 Max)
{
    public Vector2 Size => Max - Min;

    public Vector2 Centre => (Min + Max) * 0.5f;
}
