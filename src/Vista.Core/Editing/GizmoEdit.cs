using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;

namespace Vista.Core.Editing;

/// <summary>Turns a dragged gizmo matrix into the control point it describes.</summary>
public static class GizmoEdit
{
    /// <summary>Changes below this, in metres or radians, are matrix round-off, not a drag.</summary>
    public const float Tolerance = 1e-4f;

    /// <summary>The frame a ring turns in: level for yaw, yaw and pitch for pitch, the full aim for roll.</summary>
    public static Matrix4x4 RingFrame(ControlPoint point, GimbalRing ring) =>
        ring switch
        {
            GimbalRing.Yaw => PoseMatrix.From(point.Position, point.Yaw, 0f, 0f),
            GimbalRing.Pitch => PoseMatrix.From(point.Position, point.Yaw, point.Pitch, 0f),
            _ => PoseMatrix.From(point.Position, point.Yaw, point.Pitch, point.Roll),
        };

    /// <summary>The point moved to the dragged matrix's position, or <paramref name="original"/> itself when it did not move.</summary>
    public static ControlPoint Move(ControlPoint original, Matrix4x4 dragged)
    {
        var position = dragged.Translation;
        return Vector3.Distance(position, original.Position) <= Tolerance
            ? original
            : original with
            {
                Position = position,
            };
    }

    /// <summary>The point turned by its dragged ring frame — yaw or roll alone, or all three for pitch, since going over the top turns them together — or <paramref name="original"/> itself when it did not turn.</summary>
    public static ControlPoint Rotate(ControlPoint original, GimbalRing ring, Matrix4x4 dragged)
    {
        var forward = PoseMatrix.Forward(dragged);
        switch (ring)
        {
            case GimbalRing.Yaw:
                var yaw = CameraRotation.YawPitch(forward).Yaw;
                return Same(yaw, original.Yaw) ? original : original with { Yaw = yaw };

            case GimbalRing.Pitch:
                // The ring frame carries roll 0; re-roll its dragged up by the original roll before reading
                // the angles back, so a drag past vertical goes over the top instead of clamping.
                var rolledUp = CameraRotation.RollUp(PoseMatrix.Up(dragged), forward, original.Roll);
                var (pitchYaw, pitch, pitchRoll) = CameraRotation.ToAngles(CameraRotation.FromBasis(forward, rolledUp));
                var turned = original with
                {
                    Yaw = Same(pitchYaw, original.Yaw) ? original.Yaw : pitchYaw,
                    Pitch = Same(pitch, original.Pitch) ? original.Pitch : pitch,
                    Roll = Same(pitchRoll, original.Roll) ? original.Roll : pitchRoll,
                };
                return turned == original ? original : turned;

            default:
                var roll = PoseMatrix.ToPose(dragged).Roll;
                return Same(roll, original.Roll) ? original : original with { Roll = roll };
        }
    }

    /// <summary>The anchor turned to the dragged matrix's yaw when <paramref name="rotate"/>, else moved to its position.</summary>
    public static Anchor MoveAnchor(Anchor start, Matrix4x4 dragged, bool rotate) =>
        rotate
            ? start with
            {
                Yaw = CameraRotation.YawPitch(PoseMatrix.Forward(dragged)).Yaw,
            }
            : start with
            {
                Position = dragged.Translation,
            };

    /// <summary>True when angles <paramref name="a"/> and <paramref name="b"/> differ by no more than round-off.</summary>
    public static bool Same(float a, float b) => MathF.Abs(Angles.Delta(b, a)) <= Tolerance;

    /// <summary><paramref name="wanted"/>, or the angle <paramref name="there"/> already when they're the same, so that it doesn't flip between equal angles.</summary>
    public static float Steady(float? there, float wanted) =>
        there is { } angle && Same(angle, wanted) ? angle : wanted;
}
