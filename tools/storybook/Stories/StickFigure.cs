using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Plugin.Editor;

namespace Storybook.Stories;

/// <summary>A stick figure in the place of a character, who strides, runs, turns and waves as the timeline has them.</summary>
internal static class StickFigure
{
    private const float Hip = 0.85f;
    private const float Neck = 1.4f;
    private const float Head = 1.62f;
    private const float HeadRadius = 0.17f;
    private const float Bone = Hip / 2f;
    private const float ArmBone = 0.3f;
    private const float Shoulder = 0.2f;

    private const float Thickness = 3f;
    private const uint Colour = 0xE0E8E0D8;

    /// <summary>Draws them standing at <paramref name="at"/>, facing <paramref name="rotation"/>, doing what <paramref name="moment"/> says, or nothing for null.</summary>
    public static void Draw(ImDrawListPtr list, EditorView view, Vector3 at, float rotation, ActorMoment? moment)
    {
        var ahead = new Vector3(MathF.Sin(rotation), 0f, MathF.Cos(rotation));
        var left = new Vector3(ahead.Z, 0f, -ahead.X);
        var pose = PoseOf(moment);

        // A joint, from how far ahead, up and to the left of the feet it is.
        Vector3 Joint(Vector3 p) => at + (ahead * p.X) + (Vector3.UnitY * (p.Y + pose.Lift)) + (left * p.Z);
        void Line(Vector3 from, Vector3 to) => Overlay.DrawEdge(list, view, Joint(from), Joint(to), Colour, Thickness);

        var neck = new Vector3(pose.Lean, Neck, 0f);
        var hip = new Vector3(0f, Hip, 0f);
        Line(hip, neck);
        foreach (var side in (ReadOnlySpan<float>)[1f, -1f])
        {
            var (thigh, shin) = pose.Leg(side);
            var knee = hip + Along(thigh, Bone, 0.09f * side);
            Line(hip, knee);
            Line(knee, knee + Along(shin, Bone, 0f));

            var (upper, lower) = pose.Arm(side);
            var shoulder = neck + new Vector3(0f, -0.06f, 0f);
            var elbow = shoulder + Along(upper, ArmBone, Shoulder * side);
            Line(shoulder, elbow);
            Line(elbow, elbow + Along(lower, ArmBone, 0.04f * side));
        }

        var head = new Vector3(pose.Lean * 1.1f, Head, 0f);
        if (view.ToScreenBeyondNear(Joint(head)) is not { } centre)
            return;
        if (view.ToScreenBeyondNear(Joint(head + new Vector3(0f, HeadRadius, 0f))) is { } top)
            list.AddCircle(centre, Vector2.Distance(centre, top), Colour, 0, Thickness);
        // Which way they face.
        Line(head + new Vector3(HeadRadius, 0f, 0f), head + new Vector3(HeadRadius + 0.14f, -0.02f, 0f));
    }

    /// <summary>A bone <paramref name="length"/> long that hangs straight down at 0 and swings ahead by <paramref name="angle"/>, going <paramref name="out"/> to the side.</summary>
    private static Vector3 Along(float angle, float length, float @out) =>
        new(MathF.Sin(angle) * length, -MathF.Cos(angle) * length, @out);

    private static Pose PoseOf(ActorMoment? now)
    {
        if (now is not { } moment)
            return new Pose(0f, 0f, 0f, false, 0f, 0f);
        var into = (float)moment.Into;
        return moment.Activity switch
        {
            Activity.Walking => Stride(into * 5.5f, 0.45f, 0.25f, 0.03f),
            Activity.Running => Stride(into * 9.5f, 0.85f, 1.1f, 0.22f),
            Activity.TurningLeft or Activity.TurningRight => Stride(into * 8f, 0.15f, 0.2f, 0f),
            Activity.Emoting => new Pose(0f, 0f, 0f, true, MathF.Sin(into * 9f), 0f),
            _ => new Pose(0f, 0f, 0f, false, 0f, 0f),
        };
    }

    private static Pose Stride(float phase, float swing, float bend, float lean)
    {
        // The lower foot is on the ground, so the hips come down as the legs part.
        var drop = Hip * (1f - MathF.Cos(MathF.Abs(MathF.Sin(phase)) * swing));
        return new Pose(phase, swing, bend, false, lean, -drop);
    }

    /// <summary>How the limbs are: swinging by <paramref name="Swing"/> at a point in the stride with knees and elbows bent, leaning by <paramref name="Tilt"/>, or with an arm up and waving by it.</summary>
    private readonly record struct Pose(float Phase, float Swing, float Bend, bool Waves, float Tilt, float Lift)
    {
        public float Lean => Waves ? 0f : Tilt;

        public (float Thigh, float Shin) Leg(float side)
        {
            var thigh = MathF.Sin(Phase) * Swing * side;
            // The knee bends as that leg comes forward.
            return (thigh, thigh - (Bend * MathF.Max(MathF.Cos(Phase) * side, 0f)));
        }

        public (float Upper, float Lower) Arm(float side)
        {
            if (Waves && side > 0f)
                return (2.2f, 3f + (Tilt * 0.4f));
            var upper = -MathF.Sin(Phase) * Swing * side;
            return (upper, upper + (Bend * 0.8f) + 0.1f);
        }
    }
}
