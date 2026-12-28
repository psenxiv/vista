using System.Numerics;
using Vista.Core.Choreography;

namespace Vista.Plugin.Game;

/// <summary>Made-up ground, with a low hill, in the place of the game's.</summary>
internal static class Ground
{
    /// <summary>How high it is at an X and a Z.</summary>
    public static Func<Vector2, float> Shape { get; set; } = Hill;

    public static float? Below(Vector3 point) => HeightAt(point);

    public static float? Within(Vector3 point, float reach) =>
        MathF.Abs(HeightAt(point) - point.Y) <= reach ? HeightAt(point) : null;

    public static float? Near(Vector3 point, float reach) => Within(point, reach) ?? Below(point);

    public static Vector3 Footed(Vector3 point) =>
        point with
        {
            Y = Footing.Height(point.Y, Within(point, Footing.Reach)),
        };

    /// <summary>Always null: nothing is picked from the storybook's world.</summary>
    public static Vector3? Under(Vector2 screen) => null;

    public static float HeightAt(Vector3 point) => Shape(new Vector2(point.X, point.Z));

    /// <summary>A low hill.</summary>
    public static float Hill(Vector2 at) => 1.6f * MathF.Exp(-Vector2.DistanceSquared(at, new Vector2(5f, 1f)) / 9f);
}
