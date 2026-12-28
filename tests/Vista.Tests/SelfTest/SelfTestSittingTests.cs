#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestSittingTests
{
    /// <summary>The game's mode for sitting in place, whose parameter is 2 on a chair and 1 on the ground.</summary>
    private const byte Seated = 11;

    private static readonly ActorSitting Chair = new(SeatKind.Chair, Height: 0.3f, Depth: 0.2f);

    /// <summary>Seated on a chair at (1, 2, 3) facing +X, a quarter turn: 0.3 up is +Y, and 0.2 back from +X is −X.</summary>
    private static readonly ActorRead OnChair = new(
        new Vector3(1f, 2f, 3f),
        MathF.PI / 2f,
        new Vector3(0.8f, 2.3f, 3f),
        MathF.PI / 2f,
        Vector3.Zero,
        Seated,
        2,
        643
    );

    /// <summary>Ten frames that aren't counted, whatever they read, then one of <paramref name="read"/> at 12.5 s.</summary>
    private static SelfTestSitting After(ActorRead? read, ActorSitting? seat = null)
    {
        var sitting = new SelfTestSitting("Lead", Seated);
        for (var i = 0; i < 10; i++)
            sitting.Check(12.0, seat ?? Chair, null);
        sitting.Check(12.5, seat ?? Chair, read);
        return sitting;
    }

    private static void FailsWith(string wrong, SelfTestSitting sitting) =>
        Assert.Equal(
            SelfTestResult.Fail("sitting", $"1 frame judged, 1 failed; first failure: Lead at 12.50 s: {wrong}"),
            sitting.Result()
        );

    [Fact]
    public void ABodyAtTheSeatsHeightAndDepthInTheSeatedModePasses()
    {
        var sitting = After(OnChair);

        Assert.Equal(
            SelfTestResult.Pass("sitting", "1 frame; in the seated mode, body within 0.000 y of its place"),
            sitting.Result()
        );
        Assert.Equal(
            "sitting: largest 0.0000 y (Lead at 12.50 s); first right on frame 11 of 11; 0 of 1 failed",
            sitting.Facts
        );
    }

    [Fact]
    public void ABodyJustInsideTheLimitPassesAndPastItFails()
    {
        // Raised 0.049 and 0.051; the limit is 0.05.
        Assert.Equal(
            SelfTestOutcome.Pass,
            After(OnChair with { ModelPosition = new Vector3(0.8f, 2.349f, 3f) }).Result().Outcome
        );
        FailsWith(
            "body 0.051 y off its place, expected within 0.05 y",
            After(OnChair with { ModelPosition = new Vector3(0.8f, 2.351f, 3f) })
        );
    }

    [Fact]
    public void ABodyLeftOnTheActorFails() =>
        // √(0.3² + 0.2²) = 0.361.
        FailsWith(
            "body 0.361 y off its place, expected within 0.05 y",
            After(OnChair with { ModelPosition = new Vector3(1f, 2f, 3f) })
        );

    [Fact]
    public void AnotherModeOrSeatFails()
    {
        FailsWith("mode 1 0, expected 11 2", After(OnChair with { Mode = 1, ModeParam = 0 }));
        FailsWith("mode 11 1, expected 11 2", After(OnChair with { ModeParam = 1 }));
    }

    [Fact]
    public void OnTheGroundTheBodyIsOnTheActor() =>
        Assert.Equal(
            SelfTestOutcome.Pass,
            After(
                    OnChair with
                    {
                        ModelPosition = new Vector3(1f, 2f, 3f),
                        ModeParam = 1,
                    },
                    new ActorSitting(SeatKind.Ground)
                )
                .Result()
                .Outcome
        );

    [Fact]
    public void AMissingReadingOrSeatFails()
    {
        FailsWith("not read", After(null));
        FailsWith("no seat to judge by", After(OnChair, ActorSitting.Standing));
    }

    [Fact]
    public void NoFramePastTheFirstTenFails()
    {
        var sitting = new SelfTestSitting("Lead", Seated);
        for (var i = 0; i < 10; i++)
            sitting.Check(12.0, Chair, OnChair);

        Assert.Equal(SelfTestResult.Fail("sitting", "no frames judged for Lead"), sitting.Result());
    }

    [Fact]
    public void NeverRightIsSaidInTheLog() =>
        Assert.Equal("sitting: largest none read; first right on frame none of 11; 1 of 1 failed", After(null).Facts);
}
#endif
