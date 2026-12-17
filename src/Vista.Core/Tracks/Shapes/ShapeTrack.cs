using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Tracks.Shapes;

/// <summary>Builds a shape as a track and works out where it goes.</summary>
public static class ShapeTrack
{
    /// <summary>What a kind is called, as its track's name and in the window's list.</summary>
    public static string Name(ShapeKind kind) =>
        kind switch
        {
            ShapeKind.Circle => "Circle",
            ShapeKind.Spiral => "Spiral",
            ShapeKind.Loop => "Loop-de-loop",
            _ => "Square",
        };

    /// <summary>The track aim an aim choice gives.</summary>
    public static AimMode Aim(ShapeAim aim) =>
        aim switch
        {
            ShapeAim.LookAt => AimMode.LookAt,
            ShapeAim.Travel => AimMode.PathTangent,
            _ => AimMode.AimKeys,
        };

    /// <summary>Whether an aim choice aims at the shape's Look At spot, so the spot is shown to be moved.</summary>
    public static bool ShowsSpot(ShapeAim aim) => aim != ShapeAim.Travel;

    /// <summary>The shape as a track local to an anchor at <see cref="Anchor.Origin"/>, each point facing the Look At spot, which is <paramref name="lookAt"/> or else the centre.</summary>
    public static Track Build(ShapeSettings s, float fov, Vector3? lookAt = null)
    {
        var spot = lookAt ?? ShapePath.Centre(s);
        var points = ShapePath
            .Positions(s)
            .Select(p =>
            {
                var (yaw, pitch) = TrackAim.Toward(p, spot) ?? (0f, 0f);
                return new ControlPoint(p, yaw, pitch, fov);
            })
            .ToArray();
        return TrackEditing.Empty(Aim(s.Aim), Name(s.Kind)) with
        {
            Points = points,
            Timing = points.Select(_ => new PointTiming()).ToArray(),
            LookAt = spot,
            LookAtPlaced = true,
        };
    }

    /// <summary>Where the shape goes: on the ground ahead of the camera by its reach and a margin, facing the way the camera does.</summary>
    public static Anchor Place(ShapeSettings s, Vector3 camera, float cameraYaw, Func<Vector3, float?> groundBelow)
    {
        var spot = camera + CameraRotation.Direction(cameraYaw, 0f) * (ShapePath.Reach(s) + ShapeLimits.Margin);
        return new Anchor(spot with { Y = groundBelow(spot) ?? camera.Y }, cameraYaw);
    }

    /// <summary>The track in the world that adding <paramref name="shape"/> at <paramref name="anchor"/> to <paramref name="scene"/> would give.</summary>
    public static Track Preview(Scene scene, Track shape, Anchor anchor)
    {
        var (placed, added) = Presets.Place(scene, new Preset(shape, anchor.Yaw), anchor.Position);
        return SceneGeometry.InWorld(placed, SceneEditing.Get(placed, added));
    }
}
