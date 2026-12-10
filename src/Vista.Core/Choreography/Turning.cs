using System.Numerics;
using Vista.Core.Camera;

namespace Vista.Core.Choreography;

/// <summary>How an actor turns from one rotation to another.</summary>
public static class Turning
{
    /// <summary>Rotations closer than this, in radians, count as the same.</summary>
    private const float Tolerance = 0.5f * Angles.Degree;

    /// <summary>The angle wrapped to (−π, π].</summary>
    public static float Wrap(float angle)
    {
        var wrapped = Angles.Wrap(angle);
        return wrapped <= -MathF.PI ? MathF.PI : wrapped;
    }

    /// <summary>The camera's yaw that faces the way an actor with <paramref name="rotation"/> does, half a turn from it.</summary>
    public static float YawOf(float rotation) => Angles.Wrap(rotation + MathF.PI);

    /// <summary>The rotation of an actor that faces the way a camera at <paramref name="yaw"/> does.</summary>
    public static float RotationOf(float yaw) => Wrap(yaw - MathF.PI);

    /// <summary>The rotation a model with <paramref name="rotation"/> faces, as an actor's rotation; it's taken to turn only about the vertical.</summary>
    public static float FacingOf(Quaternion rotation) => Angles.Wrap(2f * MathF.Atan2(rotation.Y, rotation.W));

    /// <summary>A model's rotation that faces the way an actor with <paramref name="rotation"/> does.</summary>
    public static Quaternion ModelRotation(float rotation) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, rotation);

    /// <summary>A draw offset as the game applies it to the model of an actor with <paramref name="rotation"/>: turned with them about the vertical.</summary>
    public static Vector3 DrawOffset(Vector3 offset, float rotation) =>
        Vector3.Transform(offset, ModelRotation(rotation));

    /// <summary>The signed angle to turn through, the short way, left for half a turn, or 0 when the rotations count as the same.</summary>
    public static float Sweep(float from, float to)
    {
        var delta = Angles.Delta(from, to);
        if (MathF.Abs(delta) < Tolerance)
            return 0f;
        return MathF.PI + delta < Tolerance ? delta + MathF.Tau : delta;
    }
}
