using System.Numerics;

namespace Vista.Core.Tracks.Shapes;

/// <summary>A shape's positions, centre and reach, local to an anchor at its centre on the ground (+y up, −z away from the camera that placed it).</summary>
public static class ShapePath
{
    /// <summary>The positions along the shape, in order; a closed shape ends on its first.</summary>
    public static Vector3[] Positions(ShapeSettings settings)
    {
        var s = ShapeLimits.Hold(settings);
        return s.Kind switch
        {
            ShapeKind.Circle => Circle(s),
            ShapeKind.Spiral => Spiral(s),
            ShapeKind.Square => Square(s),
            ShapeKind.Loop => Loop(s),
            _ => FigureEight(s),
        };
    }

    /// <summary>The middle of the shape.</summary>
    public static Vector3 Centre(ShapeSettings settings)
    {
        var s = ShapeLimits.Hold(settings);
        return s.Kind switch
        {
            ShapeKind.Spiral => new Vector3(0f, s.Height + s.Rise / 2f, 0f),
            ShapeKind.Loop => new Vector3(0f, s.Height + s.Radius, 0f),
            _ => new Vector3(0f, s.Height, 0f),
        };
    }

    /// <summary>How far the shape reaches from its centre across the ground, in yalms.</summary>
    public static float Reach(ShapeSettings settings)
    {
        var s = ShapeLimits.Hold(settings);
        return s.Kind switch
        {
            ShapeKind.Circle => s.Radius,
            ShapeKind.Spiral => Math.Max(s.Radius, s.EndRadius),
            ShapeKind.Loop => Math.Max(s.RunLength, s.Radius),
            _ => Math.Max(s.Width, s.Depth) / 2f,
        };
    }

    private static Vector3[] Circle(ShapeSettings s)
    {
        var p = new Vector3[s.Points + 1];
        for (var i = 0; i <= s.Points; i++)
        {
            var theta = MathF.Tau * i / s.Points;
            p[i] = new Vector3(s.Radius * MathF.Sin(theta), s.Height, s.Radius * MathF.Cos(theta));
        }
        return p;
    }

    private static Vector3[] Spiral(ShapeSettings s)
    {
        var m = Math.Max(2, (int)MathF.Round(s.Points * s.Turns));
        var p = new Vector3[m + 1];
        for (var i = 0; i <= m; i++)
        {
            var t = (float)i / m;
            var theta = MathF.Tau * s.Turns * t;
            var rho = s.Radius + (s.EndRadius - s.Radius) * t;
            p[i] = new Vector3(rho * MathF.Sin(theta), s.Height + s.Rise * t, rho * MathF.Cos(theta));
        }
        return p;
    }

    private static Vector3[] Square(ShapeSettings s)
    {
        var (hw, hd) = (s.Width / 2f, s.Depth / 2f);
        Vector3[] corners =
        [
            new(-hw, s.Height, hd),
            new(hw, s.Height, hd),
            new(hw, s.Height, -hd),
            new(-hw, s.Height, -hd),
        ];
        var k = s.Points;
        var p = new Vector3[4 * k + 1];
        for (var side = 0; side < 4; side++)
        {
            var (c, next) = (corners[side], corners[(side + 1) % 4]);
            for (var j = 0; j < k; j++)
                p[side * k + j] = c + (float)j / k * (next - c);
        }
        p[4 * k] = p[0];
        return p;
    }

    private static Vector3[] Loop(ShapeSettings s)
    {
        var (n, drift) = (s.Points, ShapeLimits.LoopDrift);
        var p = new Vector3[n + 3];
        p[0] = new Vector3(-s.RunLength, s.Height, -drift / 2f);
        for (var i = 0; i <= n; i++)
        {
            var phi = MathF.Tau * i / n;
            p[i + 1] = new Vector3(
                s.Radius * MathF.Sin(phi),
                s.Height + s.Radius * (1f - MathF.Cos(phi)),
                -drift / 2f + drift * i / n
            );
        }
        p[n + 2] = new Vector3(s.RunLength, s.Height, drift / 2f);
        return p;
    }

    private static Vector3[] FigureEight(ShapeSettings s)
    {
        var p = new Vector3[s.Points + 1];
        for (var i = 0; i <= s.Points; i++)
        {
            var theta = MathF.Tau * i / s.Points;
            p[i] = new Vector3(s.Width / 2f * MathF.Sin(theta), s.Height, s.Depth / 2f * MathF.Sin(2f * theta));
        }
        return p;
    }
}
