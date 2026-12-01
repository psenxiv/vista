using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Plugin.Editor;

namespace Storybook.Stories;

/// <summary>A stick figure in the place of a character, who walks, runs, turns and emotes as the timeline has them, in a few emotes' own way.</summary>
internal static class StickFigure
{
    private const float Hip = 0.85f;
    private const float Back = 0.55f;
    private const float Head = 0.22f;
    private const float HeadRadius = 0.17f;
    private const float LegBone = Hip / 2f;
    private const float ArmBone = 0.3f;
    private const float Nose = 0.14f;
    private const float Thickness = 3f;

    /// <summary>Draws them standing at <paramref name="at"/>, facing <paramref name="rotation"/>, doing what <paramref name="moment"/> says, with the emote's name, or nothing for null.</summary>
    public static void Draw(
        ImDrawListPtr list,
        EditorView view,
        Vector3 at,
        float rotation,
        ActorMoment? moment,
        string emote,
        uint colour
    )
    {
        var ahead = new Vector3(MathF.Sin(rotation), 0f, MathF.Cos(rotation));
        var left = new Vector3(ahead.Z, 0f, -ahead.X);
        var pose = PoseOf(moment, emote);

        // A joint, from how far ahead, up and to the left of the feet it is.
        Vector3 Joint(Vector3 p) => at + (ahead * p.X) + (Vector3.UnitY * (p.Y + pose.Lift)) + (left * p.Z);
        void Line(Vector3 from, Vector3 to) => Overlay.DrawEdge(list, view, Joint(from), Joint(to), colour, Thickness);

        var hip = new Vector3(0f, Hip, 0f);
        var spine = new Vector3(MathF.Sin(pose.Lean), MathF.Cos(pose.Lean), 0f);
        var neck = hip + (spine * Back);
        Line(hip, neck);
        Limb(hip, pose.LeftLeg, 1f, LegBone);
        Limb(hip, pose.RightLeg, -1f, LegBone);
        Limb(neck - (spine * 0.06f), pose.LeftArm, 1f, ArmBone);
        Limb(neck - (spine * 0.06f), pose.RightArm, -1f, ArmBone);

        var head = neck + (spine * Head);
        if (
            view.ToScreenBeyondNear(Joint(head)) is not { } centre
            || view.ToScreenBeyondNear(Joint(head + (spine * HeadRadius))) is not { } top
        )
            return;
        list.AddCircle(centre, Vector2.Distance(centre, top), colour, 0, Thickness);
        var face = new Vector3(spine.Y, -spine.X, 0f);
        Line(head + (face * HeadRadius), head + (face * (HeadRadius + Nose)));

        void Limb(Vector3 from, Bones bones, float side, float length)
        {
            var bend = from + Along(bones.Upper, length, bones.Out * side);
            Line(from, bend);
            Line(bend, bend + Along(bones.Lower, length, bones.OutLower * side));
        }
    }

    /// <summary>A bone <paramref name="length"/> long that hangs straight down at 0 and swings ahead by <paramref name="angle"/>, going <paramref name="out"/> to the side.</summary>
    private static Vector3 Along(float angle, float length, float @out) =>
        new(MathF.Sin(angle) * length, -MathF.Cos(angle) * length, @out);

    private static Pose PoseOf(ActorMoment? now, string emote)
    {
        if (now is not { } moment)
            return Standing;
        var into = (float)moment.Into;
        return moment.Activity switch
        {
            Activity.Walking => Stride(into * 5.5f, 0.45f, 0.25f, 0.05f),
            Activity.Running => Stride(into * 9.5f, 0.85f, 1.1f, 0.3f),
            Activity.TurningLeft or Activity.TurningRight => Stride(into * 8f, 0.15f, 0.2f, 0f),
            Activity.Emoting => Emote(emote, into),
            _ => Standing,
        };
    }

    private static Pose Emote(string name, float into) =>
        name switch
        {
            "Bow" => Bow(MathF.Sin(Math.Clamp(into / 1.6f, 0f, 1f) * MathF.PI)),
            "Cheer" => Cheer(MathF.Abs(MathF.Sin(into * 7f))),
            "Clap" => Clap(0.5f + (0.5f * MathF.Sin(into * 16f))),
            _ when name.Contains("Dance", StringComparison.Ordinal) => Dance(into * MathF.Tau * 1.1f),
            _ when name.Contains("Sit", StringComparison.Ordinal) => Standing with
            {
                Lift = -0.62f,
                Lean = -0.15f,
                LeftLeg = new Bones(1.75f, 0.9f, 0.1f, 0f),
                RightLeg = new Bones(1.75f, 0.9f, 0.1f, 0f),
            },
            _ => Standing with { LeftArm = new Bones(2.2f, 3f + (MathF.Sin(into * 9f) * 0.4f), 0.2f, 0.04f) },
        };

    private static Pose Standing =>
        new(0f, 0f, new Bones(0f, 0f, 0.09f, 0f), new Bones(0f, 0f, 0.09f, 0f), Arm(0f, 0.1f), Arm(0f, 0.1f));

    private static Bones Arm(float upper, float lower) => new(upper, lower, 0.2f, 0.04f);

    private static Pose Bow(float depth) =>
        Standing with
        {
            Lean = 1.25f * depth,
            LeftArm = Arm(0.5f * depth, 0.2f),
            RightArm = new Bones(0.9f * depth, 1.6f * depth, 0.05f, -0.15f * depth),
        };

    private static Pose Cheer(float high) =>
        Standing with
        {
            Lift = 0.28f * high,
            LeftArm = new Bones(2.5f + (0.4f * high), 3.1f, 0.12f, 0.06f),
            RightArm = new Bones(2.5f + (0.4f * high), 3.1f, 0.12f, 0.06f),
            LeftLeg = new Bones(0.25f * high, -0.35f * high, 0.12f, 0.03f),
            RightLeg = new Bones(0.25f * high, -0.35f * high, 0.12f, 0.03f),
        };

    private static Pose Clap(float apart) =>
        Standing with
        {
            LeftArm = new Bones(0.8f, 1.7f, 0.18f, -0.17f + (0.22f * apart)),
            RightArm = new Bones(0.8f, 1.7f, 0.18f, -0.17f + (0.22f * apart)),
        };

    private static Pose Dance(float phase)
    {
        var beat = MathF.Sin(phase);
        var bounce = MathF.Abs(MathF.Cos(phase));
        return new Pose(
            0.12f * beat,
            0.1f * bounce,
            new Bones(MathF.Max(beat, 0f) * 1.1f, -0.2f * MathF.Max(beat, 0f), 0.11f, 0.02f),
            new Bones(MathF.Max(-beat, 0f) * 1.1f, -0.2f * MathF.Max(-beat, 0f), 0.11f, 0.02f),
            new Bones(1.5f + (1.3f * beat), 2.1f + (1f * beat), 0.24f, 0.08f),
            new Bones(1.5f - (1.3f * beat), 2.1f - (1f * beat), 0.24f, 0.08f)
        );
    }

    private static Pose Stride(float phase, float swing, float bend, float lean)
    {
        // The lower foot is on the ground, so the hips come down as the legs part.
        var drop = Hip * (1f - MathF.Cos(MathF.Abs(MathF.Sin(phase)) * swing));
        return new Pose(lean, -drop, Leg(1f), Leg(-1f), Swinging(1f), Swinging(-1f));

        // The knee bends as that leg comes forward.
        Bones Leg(float side)
        {
            var thigh = MathF.Sin(phase) * swing * side;
            return new Bones(thigh, thigh - (bend * MathF.Max(MathF.Cos(phase) * side, 0f)), 0.09f, 0f);
        }

        Bones Swinging(float side)
        {
            var upper = -MathF.Sin(phase) * swing * side;
            return Arm(upper, upper + (bend * 0.8f) + 0.1f);
        }
    }

    /// <summary>A limb's two bones: how far each swings ahead from hanging straight down, and goes out to the side.</summary>
    private readonly record struct Bones(float Upper, float Lower, float Out, float OutLower);

    /// <summary>How far the back leans ahead, how far the whole figure is off the ground, and the limbs.</summary>
    private readonly record struct Pose(
        float Lean,
        float Lift,
        Bones LeftLeg,
        Bones RightLeg,
        Bones LeftArm,
        Bones RightArm
    );
}
