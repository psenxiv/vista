using System.Numerics;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using Vista.Core.Choreography;

namespace Vista.Plugin.Game;

/// <summary>Finds the ground under a world point: the first collision hit straight down, else the character's feet.</summary>
internal static class Ground
{
    private const float MaxDrop = 1000f;

    /// <summary>The ground's height under <paramref name="point"/>, the character's foot height when nothing is hit, or null.</summary>
    public static float? Below(Vector3 point)
    {
        if (BGCollisionModule.RaycastMaterialFilter(point, -Vector3.UnitY, out var hit, MaxDrop))
            return hit.Point.Y;
        return Plugin.ObjectTable.LocalPlayer?.Position.Y;
    }

    /// <summary>The ground's height no more than <paramref name="reach"/> above or below <paramref name="point"/>, or null when nothing is hit.</summary>
    public static float? Within(Vector3 point, float reach) =>
        BGCollisionModule.RaycastMaterialFilter(
            point + (Vector3.UnitY * reach),
            -Vector3.UnitY,
            out var hit,
            2f * reach
        )
            ? hit.Point.Y
            : null;

    /// <summary>Where an actor at <paramref name="point"/> stands: on the ground within <see cref="Footing.Reach"/> of it, else at the point.</summary>
    public static Vector3 Footed(Vector3 point) =>
        point with
        {
            Y = Footing.Height(point.Y, Within(point, Footing.Reach)),
        };

    /// <summary>The ground's height near <paramref name="point"/>: within <paramref name="reach"/> above or below it, else straight down.</summary>
    public static float? Near(Vector3 point, float reach) => Within(point, reach) ?? Below(point);
}
