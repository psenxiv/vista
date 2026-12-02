using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Plugin.Editor;

namespace Storybook.Stories;

/// <summary>A camera that goes round a place on the ground: a drag of the left button turns it, of the right or middle one slides it, and the wheel brings it nearer.</summary>
internal sealed class OrbitCamera
{
    private const float Lens = 0.8f;
    private const float Near = 0.1f;
    private const float Far = 1000f;

    private const float TurnPerPixel = 0.006f;
    private const float ZoomPerNotch = 0.9f;
    private const float Closest = 2f;
    private const float Furthest = 80f;

    // Just over the ground, and just short of straight down.
    private const float Lowest = 0.03f;
    private const float Highest = 1.5f;

    private Vector3 around = new(-1f, 0f, 1f);
    private float yaw = -0.0624f;
    private float pitch = 0.4377f;
    private float distance = 17.7f;

    /// <summary>Where the camera is.</summary>
    public Vector3 Eye =>
        around
        + (
            distance
            * new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw))
        );

    /// <summary>What it sees, into the space from <paramref name="origin"/>.</summary>
    public EditorView View(Vector2 origin, Vector2 size) => View(Eye, around, Vector3.UnitY, Lens, origin, size);

    /// <summary>What is seen from <paramref name="eye"/> looking at <paramref name="at"/> with field of view <paramref name="fov"/>, into the space from <paramref name="origin"/>.</summary>
    public static EditorView View(Vector3 eye, Vector3 at, Vector3 up, float fov, Vector2 origin, Vector2 size)
    {
        var look = Matrix4x4.CreateLookAt(eye, at, up);
        var lens = Matrix4x4.CreatePerspectiveFieldOfView(fov, size.X / size.Y, Near, Far);
        return new EditorView(look * lens, look, lens, Near, origin, size);
    }

    /// <summary>Turns it by a drag of <paramref name="pixels"/>.</summary>
    public void Turn(Vector2 pixels)
    {
        yaw -= pixels.X * TurnPerPixel;
        pitch = Math.Clamp(pitch + (pixels.Y * TurnPerPixel), Lowest, Highest);
    }

    /// <summary>Slides it over the ground, so that what's under the mouse stays there, by a drag of <paramref name="pixels"/> in a view <paramref name="height"/> pixels high.</summary>
    public void Slide(Vector2 pixels, float height)
    {
        var scale = 2f * distance * MathF.Tan(Lens / 2f) / height;
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        var back = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
        around -= ((right * pixels.X) + (back * pixels.Y)) * scale;
    }

    /// <summary>Brings it nearer by wheel <paramref name="notches"/>, or further for fewer than none.</summary>
    public void Zoom(float notches) =>
        distance = Math.Clamp(distance * MathF.Pow(ZoomPerNotch, notches), Closest, Furthest);

    /// <summary>Takes the wheel and drags of the item just drawn, the left button's unless something else <paramref name="holds"/> it.</summary>
    public void TakeMouse(bool holds, float height)
    {
        var io = ImGui.GetIO();
        if (ImGui.IsItemHovered())
            Zoom(io.MouseWheel);
        if (!ImGui.IsItemActive())
            return;
        if (ImGui.IsMouseDown(ImGuiMouseButton.Right) || ImGui.IsMouseDown(ImGuiMouseButton.Middle))
            Slide(io.MouseDelta, height);
        else if (!holds)
            Turn(io.MouseDelta);
    }
}
