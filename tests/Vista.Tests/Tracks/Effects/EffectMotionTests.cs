using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Effects;
using Vista.Core.Tracks.Playback;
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
    public void ShakeSwaysAsItsSeededNoiseSays()
    {
        // An empty id seeds 0, so each phase is SplitMix64's output from seed 0 (Vigna's reference): output k + 1 for
        // phase k, >> 11, times τ/2⁵³. Shake's channels take phases 18 to 35. At clock 0 each channel is
        // 0.5 sin φ₀ + 0.3 sin φ₁ + 0.2 sin φ₂ of its three: yaw 0.073210, pitch −0.375329, right 0.188940, up 0.178614,
        // forward −0.099361, worked out apart from Vista's code.
        var track = TrackEditing.SetEffects(OnePoint() with { Id = Guid.Empty }, 0, new CameraEffects(0f, 1f));
        var frame = new CameraState(Vector3.Zero, new Vector3(0f, 0f, -10f), Vector3.UnitY, 50f);

        var swayed = EffectMotion.Apply(frame, track, new TrackEvaluator(track), 0.0, 0.0);

        // Looking down −z with +y up, right is +x and forward −z, each moved 0.12 yalms at most.
        Near(new Vector3(0.0226728f, 0.0214336f, 0.0119233f), swayed.Position, 1e-6f);
        // Yaw and pitch at most 2.5°: 0.073210 × 2.5° and −0.375329 × 2.5°.
        var (yaw, pitch) = CameraRotation.YawPitch(swayed.Forward);
        Assert.Equal(0.0031944f, yaw, 1e-5f);
        Assert.Equal(-0.0163768f, pitch, 1e-5f);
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
    // On a level frame the sway's roll is the picture's roll: at most 1° for Handheld, 1.5° for Shake, 0.6° for Walk.
    [InlineData(1f, 0f, 0f, 1f)]
    [InlineData(0f, 1f, 0f, 1.5f)]
    [InlineData(0f, 0f, 1f, 0.6f)]
    public void TheRollStaysWithinItsBound(float handheld, float shake, float walk, float bound)
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(handheld, shake, walk));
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

    [Fact]
    public void WalkBobsAtItsPace()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 0f, 1f, 2f));
        var evaluator = new TrackEvaluator(track);

        // Two steps a second: the dip comes round every 0.5 s, the side sway every 1 s.
        for (var step = 0; step <= 40; step++)
        {
            var clock = step * 0.0731;
            var now = Moved(Level, EffectMotion.Apply(Level, track, evaluator, 0.0, clock));
            var nextStep = Moved(Level, EffectMotion.Apply(Level, track, evaluator, 0.0, clock + 0.5));
            var nextPair = Moved(Level, EffectMotion.Apply(Level, track, evaluator, 0.0, clock + 1.0));
            Assert.Equal(now.Up, nextStep.Up, 1e-5f);
            Assert.Equal(now.Right, nextPair.Right, 1e-5f);
        }
    }

    [Fact]
    public void WalkPeaksBetweenFootfalls()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 0f, 1f, 2f));
        var evaluator = new TrackEvaluator(track);

        var between = EffectMotion.Apply(Level, track, evaluator, 0.0, 0.25);
        var footfall = EffectMotion.Apply(Level, track, evaluator, 0.0, 0.5);

        // At 2 steps a second, 0.25 s is half a step: the dip −0.03 × cos(π) = +0.03 y is at its top, the sway
        // 0.015 × sin(π/2) = 0.015 y and its roll 0.6° are at their widest, and the nod −0.4° × cos(π) = +0.4° looks up.
        var (right, up) = Moved(Level, between);
        Assert.Equal(0.03f, up, 1e-5f);
        Assert.Equal(0.015f, right, 1e-5f);
        Assert.Equal(0.6f, Angles.Degrees(between.Roll), 1e-3f);
        Assert.Equal(0.4f, Pitch(between), 1e-3f);
        // 0.5 s is a footfall: the dip −0.03 × cos(2π) = −0.03 y at its lowest, the sway and roll back through 0
        // (sin(π) = 0), and the nod −0.4° looking down.
        (right, up) = Moved(Level, footfall);
        Assert.Equal(-0.03f, up, 1e-5f);
        Assert.Equal(0f, right, 1e-5f);
        Assert.Equal(0f, Angles.Degrees(footfall.Roll), 1e-3f);
        Assert.Equal(-0.4f, Pitch(footfall), 1e-3f);
    }

    [Fact]
    public void APaceChangeDoesNotJump()
    {
        var track = Paced(1f, 3f, 3f);
        var evaluator = new TrackEvaluator(track);

        // Point 1 arrives at 2 s, and its pace eases in from 1 to 3 over the next 0.5 s.
        Assert.True(
            Gap(track, evaluator, 2.0, 0.001) < 1e-3f,
            $"the camera moved {Gap(track, evaluator, 2.0, 0.001)} yalms"
        );
        // At up to 3 steps a second the dip moves at most 0.03 × 2π × 3 = 0.5655 y/s and the sway 0.015 × π × 3 = 0.1414 y/s,
        // together at most 0.5829 y/s: under 0.6 mm in 1 ms anywhere in the blend, unless the stride skips.
        for (var moment = 2.0; moment <= 2.5; moment += 0.05)
            Assert.True(
                Gap(track, evaluator, moment, 0.0005) < 1e-3f,
                $"the camera moved {Gap(track, evaluator, moment, 0.0005)} yalms at {moment} s"
            );

        // Halfway through the blend the pace is halfway from 1 to 3: smoothstep(0.5) = 0.5.
        Assert.Equal(2f, EffectMotion.AmountsAt(track, evaluator, 2.25).Pace, 1e-6f);
    }

    [Theory]
    // The track's paces are 1, 3 and 2 steps a second at points arriving at 0, 2 and 4 s, so the steps taken by
    // shot time t are S(t): 1 a second to 2 s; then the 0.5 s blend from 1 to 3, whose smoothstep has area
    // 0.5 × (1 + (3 − 1) × ½) = 1; then 3 a second. S(1) = 1, S(2) = 2, S(3) = 2 + 1 + 1.5 = 4.5, S(4) = 7.5.
    // Forward, once: 3 s in is S(3).
    [InlineData(PlaybackDirection.Forward, 1.0, 3.0, 4.5)]
    // Halfway through the blend: smoothstep 3u² − 2u³ has area u³ − u⁴/2 = 0.09375 by u = ½, so the 0.25 s
    // since 2 s take 1 × 0.25 + (3 − 1) × 0.5 × 0.09375 = 0.34375 steps: S(2.25) = 2.34375.
    [InlineData(PlaybackDirection.Forward, 1.0, 2.25, 2.34375)]
    // Holding the end at 4 s, where point 1's pace of 3 still holds (point 2's eases in only after it's reached): S(4) + 2 × 3.
    [InlineData(PlaybackDirection.Forward, 1.0, 6.0, 13.5)]
    // Looping: one whole run, then S(1).
    [InlineData(PlaybackDirection.Forward, double.PositiveInfinity, 5.0, 8.5)]
    // Played twice, then held: 2 × S(4) + 2 × 3.
    [InlineData(PlaybackDirection.Forward, 2.0, 10.0, 21.0)]
    // Reverse: 1 s in is shot time 3, the last second at pace 3: S(4) − S(3).
    [InlineData(PlaybackDirection.Reverse, 1.0, 1.0, 3.0)]
    // Reverse ends at point 0 and holds there at its pace of 1: S(4) + 2 × 1.
    [InlineData(PlaybackDirection.Reverse, 1.0, 6.0, 9.5)]
    // Ping-pong, on the way back at shot time 3: S(4) out, then S(4) − S(3) back.
    [InlineData(PlaybackDirection.PingPong, 1.0, 5.0, 10.5)]
    // Ping-pong's 8 s cycle ends at point 0 and holds at pace 1: 2 × S(4) + 3 × 1.
    [InlineData(PlaybackDirection.PingPong, 1.0, 11.0, 18.0)]
    // Ping-pong looping: a whole cycle, then S(3) out again.
    [InlineData(PlaybackDirection.PingPong, double.PositiveInfinity, 11.0, 19.5)]
    public void TheStrideIsThePaceSoFar(PlaybackDirection direction, double passes, double clock, double steps)
    {
        var track = TrackEditing.SetDirection(Paced(1f, 3f, 2f), direction);

        Assert.Equal(steps, EffectMotion.Steps(track, new TrackEvaluator(track), clock, passes), 1e-5);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(double.PositiveInfinity)]
    public void AStillShotStepsAtItsPointsPace(double passes)
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 0f, 1f, 2.5f));

        // A one-point shot has no length, so played once or looping it holds from the start: 2.5 steps a second for 3 s.
        Assert.Equal(7.5, EffectMotion.Steps(track, new TrackEvaluator(track), 3.0, passes), 1e-9);
    }

    [Theory]
    // Paces 1, 3 and 2 at points arriving at 0, 2 and 4 s, the last held to 6 s. S(4) = 7.5 as above; the last
    // point's pace eases from 3 to 2 over 0.5 s, area 0.5 × (3 + (2 − 3) × ½) = 1.25, then 2 a second.
    // 5 s in: 7.5 + 1.25 + 0.5 × 2 = 9.75.
    [InlineData(5.0, 9.75)]
    // The end at 6 s is S(6) = 7.5 + 1.25 + 1.5 × 2 = 11.75; held 2 s more at the last point's pace of 2: 15.75.
    [InlineData(8.0, 15.75)]
    public void AHeldLastPointWalksAtItsOwnPace(double clock, double steps)
    {
        var track = TrackEditing.SetHold(Paced(1f, 3f, 2f), 2, 2f);

        Assert.Equal(steps, EffectMotion.Steps(track, new TrackEvaluator(track), clock, 1.0), 1e-5);
    }

    [Fact]
    public void HalfAWalkIsHalfTheBob()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 0f, 0.5f, 2f));

        var between = EffectMotion.Apply(Level, track, new TrackEvaluator(track), 0.0, 0.25);

        // Half a step in at 2 steps a second, as in WalkPeaksBetweenFootfalls, each at half its full-amount peak:
        // dip 0.03 / 2 = 0.015 y, sway 0.015 / 2 = 0.0075 y, roll 0.6° / 2 = 0.3°, nod 0.4° / 2 = 0.2°.
        var (right, up) = Moved(Level, between);
        Assert.Equal(0.015f, up, 1e-5f);
        Assert.Equal(0.0075f, right, 1e-5f);
        Assert.Equal(0.3f, Angles.Degrees(between.Roll), 1e-3f);
        Assert.Equal(0.2f, Pitch(between), 1e-3f);
    }

    [Fact]
    public void HandheldDriftsSlowly()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(1f, 0f));
        var evaluator = new TrackEvaluator(track);
        var previous = EffectMotion.Apply(Level, track, evaluator, 0.0, 0.0).Position;
        var fastest = 0f;

        for (var step = 1; step <= 1000; step++)
        {
            var position = EffectMotion.Apply(Level, track, evaluator, 0.0, step * 0.01).Position;
            fastest = MathF.Max(fastest, Vector3.Distance(previous, position));
            previous = position;
        }

        // A channel of sines at most 0.6 Hz, weights summing to 1, changes at most 2π × 0.6 = 3.7699 a second, so each
        // axis moves at most 0.04 × 3.7699 = 0.150796 y/s, together √3 × 0.150796 = 0.261187 y/s: 0.0026119 y in 0.01 s.
        Assert.True(fastest <= 0.0026119f + 1e-6f, $"the camera moved {fastest} yalms in 0.01 s");
    }

    [Fact]
    public void WalkStaysWithinItsBounds()
    {
        var track = TrackEditing.SetEffects(OnePoint(), 0, new CameraEffects(0f, 0f, 1f));
        var evaluator = new TrackEvaluator(track);
        var widest = 0f;
        var furthest = 0f;

        for (var step = 0; step <= 2000; step++)
        {
            var result = EffectMotion.Apply(Level, track, evaluator, 0.0, step * 0.005);
            widest = MathF.Max(widest, Angles.Degrees(Vectors.AngleBetween(Level.Forward, result.Forward)));
            furthest = MathF.Max(furthest, Vector3.Distance(Level.Position, result.Position));
        }

        // Only the nod turns the view, at most 0.4°; the roll leaves it be.
        Assert.True(widest <= 0.4f + 0.01f, $"the view turned {widest}°");
        // The sway (at most 0.015 y) is widest as the dip tops out (0.03 y): at most √(0.015² + 0.03²) = 0.033541 y.
        Assert.True(furthest <= 0.033541f + 1e-6f, $"the camera moved {furthest} yalms");
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2.7f)]
    public void NoWalkIsUnchanged(float pace)
    {
        var still = TrackEditing.SetEffects(ThreePoints(), 1, new CameraEffects(0f, 0f, 0f, pace));
        var handheld = WithEffects(ThreePoints(), new CameraEffects(0.5f, 0.2f, 0f, pace));
        var plain = WithEffects(ThreePoints(), new CameraEffects(0.5f, 0.2f));

        foreach (var time in new[] { 0.0, 2.1, 2.25, 3.9, 6.0 })
        {
            Assert.Equal(Level, EffectMotion.Apply(Level, still, new TrackEvaluator(still), time, time + 7.0));
            Assert.Equal(
                EffectMotion.Apply(Level, plain, new TrackEvaluator(plain), time, time + 7.0),
                EffectMotion.Apply(Level, handheld, new TrackEvaluator(handheld), time, time + 7.0)
            );
        }
    }

    /// <summary>How far the walk moves <see cref="Level"/> between <paramref name="half"/> seconds either side of <paramref name="moment"/>.</summary>
    private static float Gap(Track track, TrackEvaluator evaluator, double moment, double half) =>
        Vector3.Distance(
            EffectMotion.Apply(Level, track, evaluator, moment - half, moment - half).Position,
            EffectMotion.Apply(Level, track, evaluator, moment + half, moment + half).Position
        );

    /// <summary>A level camera turned 0.7 radians, so its axes aren't the world's.</summary>
    private static readonly CameraState Level = CameraState.FromAngles(new Vector3(3f, 1f, -2f), 0.7f, 0f, 0f, 1f);

    /// <summary>How far <paramref name="swayed"/> moved from <paramref name="frame"/> along its right and up.</summary>
    private static (float Right, float Up) Moved(CameraState frame, CameraState swayed)
    {
        var shift = swayed.Position - frame.Position;
        var up = Vector3.Normalize(frame.Up);
        return (Vector3.Dot(shift, Vector3.Cross(frame.Forward, up)), Vector3.Dot(shift, up));
    }

    /// <summary>How far <paramref name="frame"/> looks up, in degrees.</summary>
    private static float Pitch(CameraState frame) => Angles.Degrees(MathF.Asin(frame.Forward.Y));

    /// <summary><see cref="ThreePoints"/> walking at full amount, at each point's own pace.</summary>
    private static Track Paced(float first, float second, float third)
    {
        var track = ThreePoints();
        var paces = new[] { first, second, third };
        for (var i = 0; i < paces.Length; i++)
            track = TrackEditing.SetEffects(track, i, new CameraEffects(0f, 0f, 1f, paces[i]));
        return track;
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
