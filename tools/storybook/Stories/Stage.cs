using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Tracks;
using Vista.Plugin.Editor;

namespace Storybook.Stories;

/// <summary>The set of a film: the sky, the ground with a ridge at its far side that hides what's behind it, black bars, and fades.</summary>
internal sealed class Stage
{
    /// <summary>Where the ridge is highest, how far it reaches either side of that, and how high it is.</summary>
    public const float Crest = -43f;
    private const float Reach = 15f;
    private const float Height = 6.5f;

    private const float Width = 75f;
    private const float Cell = 3f;

    // The grid, over the part that's played on.
    private const float GridWidth = 48f;
    private const float GridNear = 66f;
    private const float GridSpan = 3f;
    private const float GridFades = 75f;
    private const float GridShare = 0.16f;

    private const float Far = 5000f;
    private const float SkyShare = 0.55f;
    private const int Samples = 12;
    private const float Clear = 0.05f;

    /// <summary>The sky at its top and at the horizon, and the ground, from a time on.</summary>
    public required IReadOnlyList<(double Time, Vector3 Top, Vector3 Horizon, Vector3 Ground)> Light { get; init; }

    /// <summary>How much of the picture's height each bar takes at a time.</summary>
    public required Func<double, float> Bars { get; init; }

    /// <summary>The colour over the picture at a time, with how much of it.</summary>
    public required Func<double, (Vector3 Colour, float Share)> Fade { get; init; }

    /// <summary>How high the ground is.</summary>
    public static float HeightAt(Vector2 at)
    {
        var across = (at.Y - Crest) / Reach;
        if (MathF.Abs(across) >= 1f)
            return 0f;
        var rise = 1f - (across * across);
        var uneven = 1f + (0.1f * MathF.Sin(at.X * 0.13f)) + (0.05f * MathF.Sin((at.X * 0.31f) + 1f));
        return Height * rise * rise * uneven;
    }

    /// <summary>True when the ridge is between <paramref name="eye"/> and <paramref name="place"/>.</summary>
    public bool Hides(Vector3 eye, Vector3 place)
    {
        // Only where the line between them is over the ridge.
        var along = place.Z - eye.Z;
        if (MathF.Abs(along) < 0.01f)
            return false;
        var a = Fraction.Clamp((Crest - Reach - eye.Z) / along);
        var b = Fraction.Clamp((Crest + Reach - eye.Z) / along);
        if (a == b)
            return false;
        for (var i = 1; i < Samples; i++)
        {
            var at = Vector3.Lerp(eye, place, float.Lerp(a, b, i / (float)Samples));
            if (HeightAt(new Vector2(at.X, at.Z)) > at.Y + Clear)
                return true;
        }

        return false;
    }

    /// <summary>Draws the sky and the ground.</summary>
    public void DrawBehind(ImDrawListPtr list, EditorView view, Vector3 eye, double time)
    {
        var (top, low, ground) = LightAt(time);
        var min = view.Origin;
        var max = view.Origin + view.Size;
        var forward = new Vector3(-view.GizmoView.M13, 0f, -view.GizmoView.M33);
        var horizon = view.ToScreen(eye + (Vector3.Normalize(forward) * Far))?.Y ?? min.Y;
        var line = Math.Clamp(horizon, min.Y, max.Y);
        var fades = MathF.Max(line - (view.Size.Y * SkyShare), min.Y);
        list.AddRectFilled(min, new Vector2(max.X, fades), Packed(top));
        list.AddRectFilledMultiColor(
            new Vector2(min.X, fades),
            new Vector2(max.X, line),
            Packed(top),
            Packed(top),
            Packed(low),
            Packed(low)
        );
        list.AddRectFilled(new Vector2(min.X, line), max, Packed(ground));

        var flags = list.Flags;
        list.Flags &= ~ImDrawListFlags.AntiAliasedFill;
        DrawRidge(list, view, eye, ground);
        list.Flags = flags;
        DrawGrid(list, view, eye, Vector3.Lerp(ground, Vector3.One, 0.7f));
    }

    /// <summary>Draws the bars and the fade.</summary>
    public void DrawInFront(ImDrawListPtr list, EditorView view, double time)
    {
        var min = view.Origin;
        var max = view.Origin + view.Size;
        var bar = Bars(time) * view.Size.Y;
        if (bar > 0f)
        {
            list.AddRectFilled(min, new Vector2(max.X, min.Y + bar), Packed(Vector3.Zero));
            list.AddRectFilled(new Vector2(min.X, max.Y - bar), max, Packed(Vector3.Zero));
        }

        var (colour, share) = Fade(time);
        if (share > 0f)
            list.AddRectFilled(min, max, Packed(colour, share));
    }

    /// <summary>The ridge, filled a strip at a time from the far side.</summary>
    private static void DrawRidge(ImDrawListPtr list, EditorView view, Vector3 eye, Vector3 ground)
    {
        var rows = (int)(Reach * 2f / Cell);
        for (var i = 0; i < rows; i++)
        {
            var row = eye.Z > Crest ? i : rows - 1 - i;
            var z = Crest - Reach + (row * Cell);
            for (var x = -Width; x < Width; x += Cell)
            {
                if (
                    view.ToScreenBeyondNear(Place(x, z)) is not { } a
                    || view.ToScreenBeyondNear(Place(x + Cell, z)) is not { } b
                    || view.ToScreenBeyondNear(Place(x + Cell, z + Cell)) is not { } c
                    || view.ToScreenBeyondNear(Place(x, z + Cell)) is not { } d
                )
                    continue;
                var lit = Place(x, z + (Cell / 2f)).Y / Height;
                list.AddQuadFilled(a, b, c, d, Packed(Vector3.Lerp(ground, Vector3.One, 0.06f * lit)));
            }
        }
    }

    private void DrawGrid(ImDrawListPtr list, EditorView view, Vector3 eye, Vector3 colour)
    {
        for (var x = -GridWidth; x <= GridWidth; x += GridSpan)
        for (var z = Crest - Reach; z <= GridNear; z += GridSpan)
        {
            Line(Place(x, z), Place(x, z + GridSpan));
            Line(Place(x, z), Place(x + GridSpan, z));
        }

        void Line(Vector3 from, Vector3 to)
        {
            var middle = (from + to) / 2f;
            var share = GridShare * (1f - Fraction.Clamp(Vector3.Distance(eye, middle) / GridFades));
            if (share > 0.004f && !Hides(eye, middle + (Vector3.UnitY * 0.1f)))
                Overlay.DrawEdge(list, view, from, to, Packed(colour, share), 1f);
        }
    }

    private static Vector3 Place(float x, float z) => new(x, HeightAt(new Vector2(x, z)), z);

    private (Vector3 Top, Vector3 Horizon, Vector3 Ground) LightAt(double time)
    {
        var next = 1;
        while (next < Light.Count - 1 && Light[next].Time < time)
            next++;
        var (from, to) = (Light[next - 1], Light[next]);
        var share = Fraction.Between((float)time, (float)from.Time, (float)to.Time, 1f);
        return (
            Vector3.Lerp(from.Top, to.Top, share),
            Vector3.Lerp(from.Horizon, to.Horizon, share),
            Vector3.Lerp(from.Ground, to.Ground, share)
        );
    }

    private static uint Packed(Vector3 colour, float share = 1f) =>
        ImGui.ColorConvertFloat4ToU32(new Vector4(colour, Fraction.Clamp(share)));
}
