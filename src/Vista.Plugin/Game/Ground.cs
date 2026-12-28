using System.Numerics;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using Vista.Core.Choreography;

namespace Vista.Plugin.Game;

/// <summary>Finds the ground under a world point or a place on screen, by the game's collision.</summary>
internal static unsafe class Ground
{
    private const float MaxDrop = 1000f;

    /// <summary>How far, in yalms, the ground can be from the camera.</summary>
    private const float MaxSight = 1000000f;

    /// <summary>The collision layer the ground is on.</summary>
    private const int Layer = 1;

    /// <summary>The material bits of ground: most has both, but a rug that characters stand on has only 0x2000.</summary>
    private const int Material = 0x6000;

    /// <summary>The ground's height under <paramref name="point"/>, the character's foot height when nothing is hit, or null.</summary>
    public static float? Below(Vector3 point) =>
        Hit(point, -Vector3.UnitY, MaxDrop)?.Y ?? Plugin.ObjectTable.LocalPlayer?.Position.Y;

    /// <summary>The ground's height no more than <paramref name="reach"/> above or below <paramref name="point"/>, or null when nothing is hit.</summary>
    public static float? Within(Vector3 point, float reach) =>
        Hit(point + (Vector3.UnitY * reach), -Vector3.UnitY, 2f * reach)?.Y;

    /// <summary>Where an actor at <paramref name="point"/> stands: on the ground within <see cref="Footing.Reach"/> of it, else at the point.</summary>
    public static Vector3 Footed(Vector3 point) =>
        point with
        {
            Y = Footing.Height(point.Y, Within(point, Footing.Reach)),
        };

    /// <summary>The ground's height near <paramref name="point"/>: within <paramref name="reach"/> above or below it, else straight down.</summary>
    public static float? Near(Vector3 point, float reach) => Within(point, reach) ?? Below(point);

    /// <summary>The world point seen at <paramref name="screen"/>, or null when it's outside the game's window or nothing is hit.</summary>
    public static Vector3? Under(Vector2 screen)
    {
        var viewport = ImGuiHelpers.MainViewport;
        var at = screen - viewport.Pos;
        if (at.X < 0f || at.Y < 0f || at.X > viewport.Size.X || at.Y > viewport.Size.Y)
            return null;
        var cameras = CameraManager.Instance();
        var camera = cameras == null ? null : cameras->CurrentCamera;
        if (camera == null)
            return null;
        var ray = camera->ScreenPointToRay(at);
        return Hit(ray.Origin, ray.Direction, MaxSight);
    }

    /// <summary>The first ground hit from <paramref name="origin"/> along <paramref name="direction"/>, or null.</summary>
    private static Vector3? Hit(Vector3 origin, Vector3 direction, float distance)
    {
        var framework = Framework.Instance();
        var collision = framework == null ? null : framework->BGCollisionModule;
        if (collision == null)
            return null;
        // A 64-bit mask, then a 64-bit value; a value of 0 takes a material with any of the mask's bits.
        var filter = stackalloc int[] { Material, 0, 0, 0 };
        var hit = new RaycastHit();
        return collision->RaycastMaterialFilter(&hit, &origin, &direction, distance, Layer, filter) ? hit.Point : null;
    }
}
