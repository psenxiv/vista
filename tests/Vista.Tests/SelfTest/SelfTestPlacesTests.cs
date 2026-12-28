#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestPlacesTests
{
    /// <summary>Walking at (1, 2, 3) facing 0.5 rad, on the ground.</summary>
    private static readonly ActorMoment Walking = new(
        new Vector3(1f, 2f, 3f),
        0.5f,
        Activity.Walking,
        null,
        0.0,
        0,
        0.0,
        1f
    );

    private static ActorRead At(float x, float y, float z, float rotation = 0.5f) =>
        new(new Vector3(x, y, z), rotation, Vector3.Zero, 0f, Vector3.Zero, 1, 0, 13);

    /// <summary>The result of one frame of the lead at 1.5 s.</summary>
    private static SelfTestResult Of(ActorMoment scheduled, float? ground, ActorRead? read)
    {
        var places = new SelfTestPlaces("playback", "Lead");
        places.Check("Lead", 1.5, scheduled, ground, read);
        return places.Result();
    }

    private static void FailsWith(string wrong, SelfTestResult result) =>
        Assert.Equal(
            SelfTestResult.Fail("playback", $"1 frame judged, 1 failed; first failure: Lead at 1.50 s: {wrong}"),
            result
        );

    [Fact]
    public void ReadingsJustInsideTheLimitsPassWithTheLargestErrors()
    {
        var places = new SelfTestPlaces("playback", "Lead", "Partner");
        // 0.006 along X and 0.0075 along Z are √(0.000036 + 0.00005625) = 0.0096 on the level.
        places.Check("Lead", 1.0, Walking, 2f, At(1.006f, 2f, 3.0075f));
        places.Check("Partner", 1.0, Walking, 2f, At(1f, 2.009f, 3f));
        places.Check("Lead", 1.1, Walking, 2f, At(1f, 2f, 3f, 0.519f));

        Assert.Equal(
            SelfTestResult.Pass("playback", "3 frames; within 0.010 y on the level, 0.009 y in height, 0.019 rad"),
            places.Result()
        );
        Assert.Equal(
            "playback: largest 0.0096 y on the level (Lead at 1.00 s), 0.0090 y in height (Partner at 1.00 s), 0.0190 rad (Lead at 1.10 s); 0 of 3 failed",
            places.Facts
        );
    }

    [Fact]
    public void JustPastEachLimitFailsSayingWhatWasReadAndExpected()
    {
        FailsWith("0.011 y off on the level, expected within 0.01 y", Of(Walking, 2f, At(1f, 2f, 3.011f)));
        FailsWith("height 2.011, expected 2.000 within 0.01 y", Of(Walking, 2f, At(1f, 2.011f, 3f)));
        FailsWith("facing 0.521, expected 0.500 within 0.02 rad", Of(Walking, 2f, At(1f, 2f, 3f, 0.521f)));
    }

    [Fact]
    public void FacingsEitherSideOfHalfATurnAreClose() =>
        // 3.14 and -3.14 are 2π − 6.28 = 0.0032 rad apart the short way.
        Assert.Equal(
            SelfTestResult.Pass("playback", "1 frame; within 0.000 y on the level, 0.000 y in height, 0.003 rad"),
            Of(Walking with { Rotation = 3.14f }, 2f, At(1f, 2f, 3f, -3.14f))
        );

    // The ground counts when it's no more than 2 y above or below the schedule's height of 2.
    [Theory]
    [InlineData(4f, 4f)]
    [InlineData(0f, 0f)]
    [InlineData(4.01f, 2f)]
    [InlineData(-0.01f, 2f)]
    [InlineData(null, 2f)]
    public void AnActorStandsOnGroundInReachAndOtherwiseAtTheSchedulesHeight(float? ground, float stands)
    {
        Assert.Equal(SelfTestOutcome.Pass, Of(Walking, ground, At(1f, stands, 3f)).Outcome);
        Assert.Equal(SelfTestOutcome.Fail, Of(Walking, ground, At(1f, stands + 0.02f, 3f)).Outcome);
    }

    [Fact]
    public void AnActorHeldAboveTheGroundStandsAtTheSchedulesHeight() =>
        Assert.Equal(SelfTestOutcome.Pass, Of(Walking with { Grounded = false }, 1f, At(1f, 2f, 3f)).Outcome);

    [Fact]
    public void AMissingReadingFails() => FailsWith("not read", Of(Walking, 2f, null));

    [Fact]
    public void AReadingThatIsntANumberFails() =>
        FailsWith("NaN y off on the level, expected within 0.01 y", Of(Walking, 2f, At(float.NaN, 2f, 3f)));

    [Fact]
    public void TheFirstFailureIsNamedAndAllAreCounted()
    {
        var places = new SelfTestPlaces("scrubbing", "Lead", "Partner");
        places.Check("Lead", 1.0, Walking, 2f, At(1f, 2f, 3f));
        places.Check("Partner", 1.0, Walking, 2f, At(2f, 2f, 3f));
        places.Check("Lead", 2.0, Walking, 2f, null);

        Assert.Equal(
            SelfTestResult.Fail(
                "scrubbing",
                "3 frames judged, 2 failed; first failure: Partner at 1.00 s: 1.000 y off on the level, expected within 0.01 y"
            ),
            places.Result()
        );
    }

    [Fact]
    public void EveryActorMustBeJudgedOftenEnough()
    {
        var places = new SelfTestPlaces("scrubbing", "Lead", "Partner");
        Assert.Equal(SelfTestResult.Fail("scrubbing", "no frames judged for Lead"), places.Result());
        Assert.Equal("scrubbing: largest none read, none read, none read; 0 of 0 failed", places.Facts);

        places.Check("Lead", 1.0, Walking, 2f, At(1f, 2f, 3f));
        places.Check("Lead", 2.0, Walking, 2f, At(1f, 2f, 3f));
        Assert.Equal(SelfTestResult.Fail("scrubbing", "no frames judged for Partner"), places.Result());

        places.Check("Partner", 1.0, Walking, 2f, At(1f, 2f, 3f));
        Assert.Equal(SelfTestResult.Fail("scrubbing", "1 of 2 frames judged for Partner"), places.Result(least: 2));
    }
}
#endif
