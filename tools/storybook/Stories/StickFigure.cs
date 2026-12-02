using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Camera;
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

    // Further than the near depth they're thinner, to the thinnest.
    private const float NearDepth = 18f;
    private const float Thinnest = 1.1f;

    private const float Sword = 0.85f;
    private const float Wrist = 0.5f;

    /// <summary>Draws them at <paramref name="at"/>, facing <paramref name="rotation"/>, in <paramref name="pose"/>, leaving out what <paramref name="hidden"/> says can't be seen.</summary>
    public static void Draw(
        ImDrawListPtr list,
        EditorView view,
        Vector3 at,
        float rotation,
        Pose pose,
        uint colour,
        bool armed = false,
        Func<Vector3, bool>? hidden = null
    )
    {
        var ahead = new Vector3(MathF.Sin(rotation), 0f, MathF.Cos(rotation));
        var left = new Vector3(ahead.Z, 0f, -ahead.X);
        var depth = Vector4.Transform(new Vector4(at, 1f), view.ViewProjection).W;
        var thickness = Math.Clamp(Thickness * NearDepth / MathF.Max(depth, 1f), Thinnest, Thickness);

        // A joint, from how far ahead, up and to the left of the feet it is.
        Vector3 Joint(Vector3 p) => at + (ahead * p.X) + (Vector3.UnitY * (p.Y + pose.Lift)) + (left * p.Z);
        void Line(Vector3 from, Vector3 to)
        {
            if (hidden is null || !hidden(Joint((from + to) / 2f)))
                Overlay.DrawEdge(list, view, Joint(from), Joint(to), colour, thickness);
        }

        var hip = new Vector3(0f, Hip, 0f);
        var spine = new Vector3(MathF.Sin(pose.Lean), MathF.Cos(pose.Lean), 0f);
        var neck = hip + (spine * Back);
        Line(hip, neck);
        Limb(hip, pose.LeftLeg, 1f, LegBone);
        Limb(hip, pose.RightLeg, -1f, LegBone);
        var shoulder = neck - (spine * 0.06f);
        Limb(shoulder, pose.LeftArm, 1f, ArmBone);
        var hand = Limb(shoulder, pose.RightArm, -1f, ArmBone);
        if (armed)
            Line(hand, hand + (Along(pose.RightArm.Lower + Wrist, 1f, 0f) * Sword));

        var head = neck + (spine * Head);
        if (
            view.ToScreenBeyondNear(Joint(head)) is not { } centre
            || view.ToScreenBeyondNear(Joint(head + (spine * HeadRadius))) is not { } top
            || (hidden is not null && hidden(Joint(head)))
        )
            return;
        list.AddCircle(centre, Vector2.Distance(centre, top), colour, 0, thickness);
        var face = new Vector3(spine.Y, -spine.X, 0f);
        Line(head + (face * HeadRadius), head + (face * (HeadRadius + Nose)));

        Vector3 Limb(Vector3 from, Bones bones, float side, float length)
        {
            var bend = from + Along(bones.Upper, length, bones.Out * side);
            var end = bend + Along(bones.Lower, length, bones.OutLower * side);
            Line(from, bend);
            Line(bend, end);
            return end;
        }
    }

    /// <summary>The pose for what <paramref name="moment"/> says, with the emote's name, or standing for null; <paramref name="seed"/> sets apart those who do the same.</summary>
    public static Pose PoseOf(ActorMoment? now, string emote, float seed = 0f)
    {
        if (now is not { } moment)
            return Standing;
        var into = (float)moment.Into;
        return moment.Activity switch
        {
            Activity.Walking => Stride((into * 5.5f) + seed, 0.45f, 0.25f, 0.05f),
            Activity.Running => Stride((into * 9.5f) + seed, 0.85f, 1.1f, 0.3f),
            Activity.TurningLeft or Activity.TurningRight => Stride(into * 8f, 0.15f, 0.2f, 0f),
            Activity.Emoting => Emote(emote, into, seed, moment.Emote?.Length),
            _ => Standing,
        };
    }

    /// <summary>A bone <paramref name="length"/> long that hangs straight down at 0 and swings ahead by <paramref name="angle"/>, going <paramref name="out"/> to the side.</summary>
    private static Vector3 Along(float angle, float length, float @out) =>
        new(MathF.Sin(angle) * length, -MathF.Cos(angle) * length, @out);

    private static Pose Emote(string name, float into, float seed, EmoteLength? length) =>
        name switch
        {
            "Bow" => Bow(MathF.Sin(Math.Clamp(into / 1.6f, 0f, 1f) * MathF.PI)),
            "Cheer" => Cheer(MathF.Abs(MathF.Sin(into * 7f))),
            "Clap" => Clap(0.5f + (0.5f * MathF.Sin(into * 16f))),
            "Play Dead" => Fallen(Down(into, length)),
            "Backflip" => Backflip(Math.Clamp(into / 0.95f, 0f, 1f)),
            "Battle Stance" => Guard(MathF.Sin((into * 2.4f) + seed)),
            "Box" => Fight(MathF.Sin((into * 8f) + seed)),
            "Fist Pump" => Standing with { RightArm = Arm(2.5f, 2.9f + (0.5f * MathF.Sin(into * 11f))) },
            "Flex" => Standing with { Lean = -0.1f, LeftArm = Flexed, RightArm = Flexed },
            "Hand Over" => Standing with { Lean = 0.4f, RightArm = Arm(1.05f, 1.15f) },
            "Lookout" => Standing with { Lean = 0.12f, RightArm = new Bones(1.5f, 2.6f, 0.2f, -0.16f) },
            "Point" => Standing with { Lean = 0.08f, RightArm = new Bones(1.55f, 1.6f, 0.06f, 0f) },
            "Rally" => Standing with { Lean = -0.06f, RightArm = new Bones(2.95f, 3.1f, 0.08f, 0f) },
            "Salute" => Standing with { RightArm = new Bones(1.1f, 2.75f, 0.24f, -0.2f) },
            "Shocked" => Standing with { Lean = -0.28f, LeftArm = Startled, RightArm = Startled },
            "Stagger" => Standing with { Lean = -0.18f, Lift = -0.06f, LeftArm = Arm(0.5f, 1.4f) },
            "Stretch" => Standing with { Lean = -0.12f, LeftArm = Arm(3f, 3.3f), RightArm = Arm(3f, 3.3f) },
            "Winded" => Winded(MathF.Sin(into * 6f)),
            "Zantetsuken" => Lunge,
            _ when name.Contains("Dance", StringComparison.Ordinal) => Dance(into * MathF.Tau * 1.1f),
            _ when name.Contains("Sit", StringComparison.Ordinal) => Standing with
            {
                Lift = -0.62f,
                Lean = 0.2f,
                LeftLeg = new Bones(1.75f, 0.9f, 0.1f, 0f),
                RightLeg = new Bones(1.75f, 0.9f, 0.1f, 0f),
                LeftArm = Arm(0.9f, 1.2f),
                RightArm = Arm(0.9f, 1.2f),
            },
            _ => Standing with { LeftArm = new Bones(2.2f, 3f + (MathF.Sin(into * 9f) * 0.4f), 0.2f, 0.04f) },
        };

    private static Bones Flexed => new(1.6f, 3f, 0.24f, 0.02f);

    private static Bones Startled => new(1f, 2.3f, 0.24f, 0.06f);

    private static Pose Lunge =>
        new(
            0.5f,
            -0.2f,
            new Bones(1f, 0.1f, 0.1f, 0f),
            new Bones(-0.7f, -0.8f, 0.1f, 0f),
            new Bones(-0.5f, 0.2f, 0.15f, 0f),
            new Bones(-0.9f, -0.9f, 0.16f, 0.1f)
        );

    /// <summary>How far down someone playing dead is: all the way soon after they begin, and up again as it ends.</summary>
    private static float Down(float into, EmoteLength? length)
    {
        const float Falls = 0.45f;
        const float Rises = 0.9f;
        var fall = Math.Clamp(into / Falls, 0f, 1f);
        var left = length is EmoteLength.Seconds { Value: var seconds } ? ((float)seconds - into) / Rises : 1f;
        var rise = Math.Clamp(left, 0f, 1f);
        return fall * fall * Smooth(rise);
    }

    /// <summary>The smoothstep: 0 at 0, 1 at 1, level at both ends.</summary>
    public static float Smooth(float share) => share * share * (3f - (2f * share));

    private static Pose Fallen(float down) =>
        new(
            -1.5f * down,
            -0.7f * down,
            new Bones(1.4f * down, 1.5f * down, 0.09f + (0.08f * down), 0f),
            new Bones(1.5f * down, 1.4f * down, 0.09f + (0.04f * down), 0f),
            new Bones(-1.35f * down, -1.6f * down, 0.2f, 0.04f + (0.2f * down)),
            new Bones(-1.5f * down, -1.5f * down, 0.2f, 0.04f + (0.14f * down))
        );

    /// <summary>The whole body goes once round its hips, straight, with the arms over the head.</summary>
    private static Pose Backflip(float done)
    {
        var round = -MathF.Tau * done;
        var leg = new Bones(-round, -round, 0.09f, 0f);
        var arm = Arm(MathF.PI - round, MathF.PI - round);
        return new Pose(round, 1.15f * MathF.Sin(done * MathF.PI), leg, leg, arm, arm);
    }

    private static Pose Guard(float sway) =>
        new(
            0.2f + (0.03f * sway),
            -0.09f + (0.015f * sway),
            new Bones(0.6f, 0.05f, 0.12f, 0f),
            new Bones(-0.3f, -0.5f, 0.12f, 0f),
            new Bones(0.7f, 1.7f, 0.18f, -0.04f),
            new Bones(0.6f, 1.5f + (0.08f * sway), 0.18f, -0.02f)
        );

    private static Pose Fight(float swing) =>
        Guard(swing) with
        {
            Lean = 0.22f + (0.12f * swing),
            RightArm = new Bones(1.7f - (1.1f * swing), 2.2f - (1.3f * swing), 0.18f, -0.02f),
            LeftArm = new Bones(0.8f + (0.4f * swing), 1.7f, 0.18f, -0.04f),
        };

    private static Pose Winded(float breath) =>
        Standing with
        {
            Lean = 0.85f + (0.06f * breath),
            Lift = -0.04f,
            LeftArm = new Bones(0.25f, 0.1f, 0.14f, -0.02f),
            RightArm = new Bones(0.25f, 0.1f, 0.14f, -0.02f),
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

    /// <summary>The angle <paramref name="share"/> of the short way round from one to another.</summary>
    private static float Turned(float from, float to, float share) => from + (Angles.Delta(from, to) * share);

    /// <summary>A limb's two bones: how far each swings ahead from hanging straight down, and goes out to the side.</summary>
    internal readonly record struct Bones(float Upper, float Lower, float Out, float OutLower)
    {
        public Bones Toward(Bones to, float share) =>
            new(
                Turned(Upper, to.Upper, share),
                Turned(Lower, to.Lower, share),
                float.Lerp(Out, to.Out, share),
                float.Lerp(OutLower, to.OutLower, share)
            );
    }

    /// <summary>How far the back leans ahead, how far the whole figure is off the ground, and the limbs.</summary>
    internal readonly record struct Pose(
        float Lean,
        float Lift,
        Bones LeftLeg,
        Bones RightLeg,
        Bones LeftArm,
        Bones RightArm
    )
    {
        /// <summary>The pose <paramref name="share"/> of the way to another.</summary>
        public Pose Toward(Pose to, float share) =>
            new(
                Turned(Lean, to.Lean, share),
                float.Lerp(Lift, to.Lift, share),
                LeftLeg.Toward(to.LeftLeg, share),
                RightLeg.Toward(to.RightLeg, share),
                LeftArm.Toward(to.LeftArm, share),
                RightArm.Toward(to.RightArm, share)
            );
    }
}
