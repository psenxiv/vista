using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Effects;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Tracks.Effects;

public class EffectMotionTests
{
    private static readonly Guid FirstId = new("0b7e3c52-9a41-4f6d-8c2e-5d1a7f903b64");
    private static readonly Guid SecondId = new("e4f1a9d0-3c6b-48a2-b75e-92c0d8f1a6e3");

    [Fact]
    public void NoEffectsReturnsTheFrame()
    {
        var track = ThreePoints();
        var evaluator = new TrackEvaluator(track);

        foreach (var time in new[] { 0.0, 1.0, 2.25, 3.9, 6.0 })
        {
            var frame = evaluator.Evaluate(time)!.Value;
            Assert.Equal(frame, EffectMotion.Apply(frame, track, evaluator, time, time + 7.0));
        }
    }

    [Fact]
    public void AmountsEaseAfterAPoint()
    {
        var track = TrackEditing.SetEffects(ThreePoints(), 1, new CameraEffects(0f, 1f));
        var evaluator = new TrackEvaluator(track);

        // Point 1 arrives at 2 s and the next at 4 s, so the blend takes the full 0.5 s.
        Assert.Equal(0f, EffectMotion.AmountsAt(track, evaluator, 2.0).Shake, 1e-6f);
        // Halfway through the blend: smoothstep(0.5) = 0.25 × (3 − 1) = 0.5.
        Assert.Equal(0.5f, EffectMotion.AmountsAt(track, evaluator, 2.25).Shake, 1e-6f);
        Assert.Equal(1f, EffectMotion.AmountsAt(track, evaluator, 2.5).Shake, 1e-6f);
        Assert.Equal(1f, EffectMotion.AmountsAt(track, evaluator, 3.9).Shake, 1e-6f);
    }

    [Fact]
    public void AShortLegFinishesItsBlendAtTheNextPoint()
    {
        var track = TrackEditing.SetEffects(ThreePoints(secondLeg: 0.2f), 1, new CameraEffects(0f, 1f));
        var evaluator = new TrackEvaluator(track);

        // Point 1 arrives at 2.0 s and point 2 at 2.2 s: the blend takes 0.2 s, so 2.1 s is halfway, smoothstep(0.5) = 0.5.
        Assert.Equal(0.5f, EffectMotion.AmountsAt(track, evaluator, 2.1).Shake, 1e-5f);
    }

    [Fact]
    public void AOnePointTrackHasItsPointsEffects()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0.4f, 0f));

        var amounts = EffectMotion.AmountsAt(track, new TrackEvaluator(track), 3.0);

        Assert.Equal(0.4f, amounts.Handheld, 1e-6f);
        Assert.Equal(0f, amounts.Shake, 1e-6f);
    }

    [Fact]
    public void TheSameMomentGivesTheSameOffset()
    {
        var track = TrackEditing.SetEffects(ThreePoints(), 1, new CameraEffects(0.6f, 0.3f));
        var first = new TrackEvaluator(track);
        var second = new TrackEvaluator(track);
        var frame = first.Evaluate(3.0)!.Value;

        var a = EffectMotion.Apply(frame, track, first, 3.0, 12.5);
        var b = EffectMotion.Apply(frame, track, second, 3.0, 12.5);

        Assert.NotEqual(frame, a);
        Assert.Equal(a, b);
    }

    [Fact]
    public void AnotherTrackSwaysDifferently()
    {
        var track = TrackEditing.SetEffects(ThreePoints(), 1, new CameraEffects(0.6f, 0.3f));
        var other = track with { Id = SecondId };
        var frame = new TrackEvaluator(track).Evaluate(3.0)!.Value;

        var a = EffectMotion.Apply(frame, track, new TrackEvaluator(track), 3.0, 12.5);
        var b = EffectMotion.Apply(frame, other, new TrackEvaluator(other), 3.0, 12.5);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void HandheldStaysWithinItsBounds()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(1f, 0f));
        var evaluator = new TrackEvaluator(track);
        var frame = evaluator.Evaluate(0.0)!.Value;
        var widest = 0f;
        var furthest = 0f;

        for (var step = 0; step <= 600; step++)
        {
            var result = EffectMotion.Apply(frame, track, evaluator, 0.0, step * 0.05);
            widest = MathF.Max(widest, Angles.Degrees(Vectors.AngleBetween(frame.Forward, result.Forward)));
            furthest = MathF.Max(furthest, Vector3.Distance(frame.Position, result.Position));
        }

        // Yaw and pitch each at most 1.5° turn the view at most √(1.5² + 1.5²) = 2.1213°; roll leaves it be.
        Assert.True(widest <= 2.1213f + 0.01f, $"the view turned {widest}°");
        // Right, up and forward each at most 0.04 yalms: at most √3 × 0.04 = 0.069282 yalms.
        Assert.True(furthest <= 0.069282f + 1e-6f, $"the camera moved {furthest} yalms");
    }

    [Fact]
    public void ShakeStaysWithinItsBounds()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 1f));
        var evaluator = new TrackEvaluator(track);
        var frame = evaluator.Evaluate(0.0)!.Value;
        var widest = 0f;
        var furthest = 0f;

        // Every 0.005 s over 10 s: at least seven samples a cycle of the fastest sine, 14 Hz.
        for (var step = 0; step <= 2000; step++)
        {
            var result = EffectMotion.Apply(frame, track, evaluator, 0.0, step * 0.005);
            widest = MathF.Max(widest, Angles.Degrees(Vectors.AngleBetween(frame.Forward, result.Forward)));
            furthest = MathF.Max(furthest, Vector3.Distance(frame.Position, result.Position));
        }

        // Yaw and pitch each at most 2.5° turn the view at most √(2.5² + 2.5²) = 3.5355°; roll leaves it be.
        Assert.True(widest <= 3.5355f + 0.01f, $"the view turned {widest}°");
        // Right, up and forward each at most 0.12 yalms: at most √3 × 0.12 = 0.20785 yalms.
        Assert.True(furthest <= 0.20785f + 1e-5f, $"the camera moved {furthest} yalms");
    }

    [Theory]
    // On a level frame the sway's roll is the picture's roll: at most 1° for Handheld, 1.5° for Shake.
    [InlineData(1f, 0f, 1f)]
    [InlineData(0f, 1f, 1.5f)]
    public void TheRollStaysWithinItsBound(float handheld, float shake, float bound)
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(handheld, shake));
        var evaluator = new TrackEvaluator(track);
        var frame = CameraState.FromAngles(new Vector3(3f, 1f, -2f), 0.7f, 0f, 0f, 1f);
        var widest = 0f;

        for (var step = 0; step <= 2000; step++)
        {
            var result = EffectMotion.Apply(frame, track, evaluator, 0.0, step * 0.005);
            widest = MathF.Max(widest, MathF.Abs(Angles.Degrees(result.Roll - frame.Roll)));
        }

        Assert.True(widest <= bound + 0.01f, $"the picture rolled {widest}°");
    }

    [Fact]
    public void AHeldPointEasesInFromWhenTheCameraArrives()
    {
        var track = TrackEditing.SetEffects(TrackEditing.SetHold(ThreePoints(), 1, 2f), 1, new CameraEffects(0f, 1f));
        var evaluator = new TrackEvaluator(track);

        // Point 1 arrives at 2 s and holds to 4 s, so the blend runs 2 to 2.5 s within the hold:
        // 0.25 s in is halfway, smoothstep(0.5) = 0.5, and by 2.5 s it's all Shake.
        Assert.Equal(0.5f, EffectMotion.AmountsAt(track, evaluator, 2.25).Shake, 1e-6f);
        Assert.Equal(1f, EffectMotion.AmountsAt(track, evaluator, 2.5).Shake, 1e-6f);
    }

    [Fact]
    public void HalfIsHalf()
    {
        var full = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 1f));
        var half = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 0.5f));
        var frame = new TrackEvaluator(full).Evaluate(0.0)!.Value;

        var fullShift = EffectMotion.Apply(frame, full, new TrackEvaluator(full), 0.0, 4.37).Position - frame.Position;
        var halfShift = EffectMotion.Apply(frame, half, new TrackEvaluator(half), 0.0, 4.37).Position - frame.Position;

        Assert.NotEqual(Vector3.Zero, fullShift);
        Assert.Equal(fullShift.X / 2f, halfShift.X, 1e-5f);
        Assert.Equal(fullShift.Y / 2f, halfShift.Y, 1e-5f);
        Assert.Equal(fullShift.Z / 2f, halfShift.Z, 1e-5f);
    }

    [Fact]
    public void TheSwayTurnsWithTheCamera()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 1f));
        var evaluator = new TrackEvaluator(track);
        var turn = Quaternion.CreateFromYawPitchRoll(0.9f, -0.4f, 0.3f);
        var frame = CameraState.FromAngles(new Vector3(3f, 1f, -2f), 0.7f, 0.3f, 0f, 1f);
        var turned = new CameraState(
            frame.Position,
            frame.Position + Vector3.Transform(frame.LookAt - frame.Position, turn),
            Vector3.Transform(frame.Up, turn),
            frame.Fov
        );

        var swayed = EffectMotion.Apply(frame, track, evaluator, 0.0, 4.37);
        var turnedSwayed = EffectMotion.Apply(turned, track, evaluator, 0.0, 4.37);

        // The turned frame's rotation is Q·R. Swayed in the camera's own frame, it becomes Q·R·L where the
        // original became R·L, so its move along its own right, up and forward is Q times the original's,
        // and its forward and up are Q times the original swayed frame's. Swayed about world axes,
        // it would become W·Q·R against W·R, and its move would be the original's untouched.
        var shift = swayed.Position - frame.Position;
        Assert.True(shift.Length() > 0.01f, $"the camera moved only {shift.Length()} yalms");
        Near(Vector3.Transform(shift, turn), turnedSwayed.Position - turned.Position, 1e-5f);
        Near(Vector3.Transform(swayed.Forward, turn), turnedSwayed.Forward, 1e-5f);
        Near(Vector3.Transform(swayed.Up, turn), turnedSwayed.Up, 1e-5f);
    }

    /// <summary>Points at x = 0, 10 and 20, arriving at 0 s, 2 s and 2 + <paramref name="secondLeg"/> s.</summary>
    private static Track ThreePoints(float secondLeg = 2f)
    {
        var track = TrackEditing.Empty() with { Id = FirstId };
        foreach (var x in new[] { 0f, 10f, 20f })
            track = TrackEditing.Append(track, Point(x, yaw: 0.4f, pitch: 0.2f));
        return TrackEditing.SetLegDuration(TrackEditing.SetLegDuration(track, 1, 2f), 2, secondLeg);
    }

    /// <summary>One point, turned and tilted so its axes aren't the world's.</summary>
    private static Track OnePoint() =>
        TrackEditing.Append(TrackEditing.Empty() with { Id = FirstId }, Point(3f, 1f, -2f, yaw: 0.7f, pitch: 0.3f));
}
