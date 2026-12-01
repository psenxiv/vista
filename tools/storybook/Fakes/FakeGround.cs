using System.Numerics;

namespace Vista.Plugin.Game;

/// <summary>Made-up ground, with a low hill, in the place of the game's.</summary>
internal static class Ground
{
    /// <summary>Whether the hill is left out.</summary>
    public static bool Flat { get; set; }

    public static float? Below(Vector3 point) => HeightAt(point);

    public static float? Within(Vector3 point, float reach) =>
        MathF.Abs(HeightAt(point) - point.Y) <= reach ? HeightAt(point) : null;

    public static float HeightAt(Vector3 point) =>
        Flat ? 0f : 1.6f * MathF.Exp(-Vector2.DistanceSquared(new Vector2(point.X, point.Z), new Vector2(5f, 1f)) / 9f);
}
