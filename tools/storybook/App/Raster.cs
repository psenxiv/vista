using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Storybook.App;

/// <summary>Draws ImGui's triangles into a picture.</summary>
internal static unsafe class Raster
{
    /// <summary>What ImGui drew, as a PNG at <see cref="Look.Density"/> times <paramref name="size"/> over <paramref name="background"/>.</summary>
    public static byte[] Draw(ImDrawDataPtr data, Vector2 size, uint background)
    {
        var canvas = new Canvas((int)(size.X * Look.Density), (int)(size.Y * Look.Density), background);
        for (var l = 0; l < data.CmdListsCount; l++)
        {
            var list = data.Handle->CmdLists[l];
            for (var c = 0; c < list->CmdBuffer.Size; c++)
            {
                var command = list->CmdBuffer.Data[c];
                var indices = list->IdxBuffer.Data + command.IdxOffset;
                var vertices = list->VtxBuffer.Data + command.VtxOffset;
                for (var i = 0; i + 2 < command.ElemCount; i += 3)
                    canvas.Triangle(
                        vertices[indices[i]],
                        vertices[indices[i + 1]],
                        vertices[indices[i + 2]],
                        command.ClipRect * Look.Density
                    );
            }
        }

        return Png.Of(canvas.Pixels, canvas.Width, canvas.Height);
    }

    /// <summary>A picture being drawn, three numbers a pixel.</summary>
    private sealed class Canvas
    {
        private readonly float[] pixels;

        public Canvas(int width, int height, uint background)
        {
            (Width, Height) = (width, height);
            pixels = new float[width * height * 3];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = ((background >> (16 - (8 * (i % 3)))) & 255) / 255f;
        }

        public int Width { get; }

        public int Height { get; }

        public ReadOnlySpan<float> Pixels => pixels;

        /// <summary>Draws a triangle of the font texture within <paramref name="clip"/>.</summary>
        public void Triangle(ImDrawVert a, ImDrawVert b, ImDrawVert c, Vector4 clip)
        {
            var (pa, pb, pc) = (a.Pos * Look.Density, b.Pos * Look.Density, c.Pos * Look.Density);
            var area = Cross(pb - pa, pc - pa);
            if (MathF.Abs(area) < 1e-6f)
                return;
            if (area < 0f)
                (pb, pc, b, c, area) = (pc, pb, c, b, -area);

            var (left, right) = Span(pa.X, pb.X, pc.X, clip.X, clip.Z, Width);
            var (top, bottom) = Span(pa.Y, pb.Y, pc.Y, clip.Y, clip.W, Height);
            var (colourA, colourB, colourC) = (Colour(a.Col), Colour(b.Col), Colour(c.Col));
            for (var y = top; y < bottom; y++)
            for (var x = left; x < right; x++)
            {
                var at = new Vector2(x + 0.5f, y + 0.5f);
                var wa = Cross(pc - pb, at - pb);
                var wb = Cross(pa - pc, at - pc);
                var wc = Cross(pb - pa, at - pa);
                if (!Inside(wa, pb, pc) || !Inside(wb, pc, pa) || !Inside(wc, pa, pb))
                    continue;
                (wa, wb, wc) = (wa / area, wb / area, wc / area);
                var colour = (colourA * wa) + (colourB * wb) + (colourC * wc);
                var alpha = colour.W * Texel((a.Uv * wa) + (b.Uv * wb) + (c.Uv * wc));
                var i = ((y * Width) + x) * 3;
                pixels[i] += (colour.X - pixels[i]) * alpha;
                pixels[i + 1] += (colour.Y - pixels[i + 1]) * alpha;
                pixels[i + 2] += (colour.Z - pixels[i + 2]) * alpha;
            }
        }

        private static (int From, int To) Span(float a, float b, float c, float least, float most, int limit) =>
            (
                (int)MathF.Max(MathF.Floor(MathF.Min(a, MathF.Min(b, c))), MathF.Max(0f, MathF.Floor(least))),
                (int)MathF.Min(MathF.Ceiling(MathF.Max(a, MathF.Max(b, c))), MathF.Min(limit, MathF.Ceiling(most)))
            );

        private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

        /// <summary>True inside an edge; a pixel exactly on one is drawn by only one of the triangles that share it.</summary>
        private static bool Inside(float weight, Vector2 from, Vector2 to) =>
            weight > 0f || (weight == 0f && (to.Y < from.Y || (to.Y == from.Y && to.X > from.X)));

        private static Vector4 Colour(uint c) =>
            new((c & 255) / 255f, ((c >> 8) & 255) / 255f, ((c >> 16) & 255) / 255f, (c >> 24) / 255f);

        private static float Texel(Vector2 uv)
        {
            var (pixels, width, height) = Look.Atlas;
            var (x, y) = ((uv.X * width) - 0.5f, (uv.Y * height) - 0.5f);
            var (left, top) = ((int)MathF.Floor(x), (int)MathF.Floor(y));
            var (u, v) = (x - left, y - top);
            float At(int px, int py) =>
                ((byte*)pixels)[(Math.Clamp(py, 0, height - 1) * width) + Math.Clamp(px, 0, width - 1)] / 255f;
            return float.Lerp(
                float.Lerp(At(left, top), At(left + 1, top), u),
                float.Lerp(At(left, top + 1), At(left + 1, top + 1), u),
                v
            );
        }
    }
}
