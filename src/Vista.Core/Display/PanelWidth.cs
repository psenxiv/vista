namespace Vista.Core.Display;

/// <summary>A side panel's width range, in pixels: from its own least to the most any panel is.</summary>
public readonly record struct PanelWidth(float Min, float Default)
{
    public const float Max = 600f;

    /// <summary>The Vista window's Hierarchy and Playlist panels, which start at their least.</summary>
    public static readonly PanelWidth Sides = new(240f, 240f);

    /// <summary>The Timeline window's Inspector, at least as wide as its widest row at Dalamud's font.</summary>
    public static readonly PanelWidth Inspector = new(280f, 320f);

    /// <summary><paramref name="width"/> within range; not a number gives <see cref="Default"/>.</summary>
    public float Clamp(float width) => float.IsNaN(width) ? Default : Math.Clamp(width, Min, Max);
}
