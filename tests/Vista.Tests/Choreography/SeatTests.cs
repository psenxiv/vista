using System.Numerics;
using CsCheck;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class SeatTests
{
    private const float Yalms = 0.0001f;

    private static void Is(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Yalms);
        Assert.Equal(expected.Y, actual.Y, Yalms);
        Assert.Equal(expected.Z, actual.Z, Yalms);
    }

    [Fact]
    public void AChairSeatIsHalfUpAndBackFromTheMark()
    {
        // The measured sofa: 0.5 up and 0.42 back; at rotation 0 back is −Z.
        Is(new Vector3(0f, 0.5f, -0.42f), SeatPlace.Point(Vector3.Zero, 0f, OnChair));
    }

    [Fact]
    public void AChairSeatTurnsWithTheActor()
    {
        // Turning (0, y, z) by r about +Y gives (z·sin r, y, z·cos r); at r = π/2, z = −0.42: (−0.42, 0.5, 0). Added to the mark (1, 2, 3).
        Is(new Vector3(0.58f, 2.5f, 3f), SeatPlace.Point(new Vector3(1f, 2f, 3f), MathF.PI / 2f, OnChair));
    }

    [Fact]
    public void AChairSeatAddsHeightAndDepth()
    {
        // Up 0.5 + 0.2 = 0.7; back 0.42 + 0.33 = 0.75, so z = −0.75.
        Is(
            new Vector3(0f, 0.7f, -0.75f),
            SeatPlace.Point(Vector3.Zero, 0f, new ActorSitting(SeatKind.Chair, 0, 0.2f, 0.33f))
        );
    }

    [Fact]
    public void AGroundSeatIsOnlyHeightAndDepthFromTheMark()
    {
        Is(
            new Vector3(0f, 0.2f, -0.1f),
            SeatPlace.Point(Vector3.Zero, 0f, new ActorSitting(SeatKind.Ground, 0, 0.2f, 0.1f))
        );
    }

    [Fact]
    public void AGroundSeatWithNothingIsAtTheMark()
    {
        Is(new Vector3(4f, 5f, 6f), SeatPlace.Point(new Vector3(4f, 5f, 6f), 1.2f, OnGround));
    }

    [Theory]
    [InlineData(SeatKind.Chair)]
    [InlineData(SeatKind.Ground)]
    public void TheBodyOffsetIsHeightUpAndDepthBack(SeatKind kind)
    {
        // Up by the height 0.2 and back by the depth 0.33, whatever the kind; the game turns it.
        Is(new Vector3(0f, 0.2f, -0.33f), SeatPlace.BodyOffset(new ActorSitting(kind, 0, 0.2f, 0.33f)));
    }

    [Fact]
    public void TheBodyOffsetOfADefaultSeatIsNothing() => Is(Vector3.Zero, SeatPlace.BodyOffset(OnChair));

    [Fact]
    public void ADraggedChairSeatGivesItsHeightAndDepth()
    {
        // Facing π/2, back is −X: a seat at (−1.0, 0.9, 0) from the mark is 0.9 − 0.5 = 0.4 up and 1.0 − 0.42 = 0.58 back.
        var (height, depth) = SeatPlace.FromPoint(
            Vector3.Zero,
            MathF.PI / 2f,
            SeatKind.Chair,
            new Vector3(-1.0f, 0.9f, 0f)
        );

        Assert.Equal(0.4f, height, Yalms);
        Assert.Equal(0.58f, depth, Yalms);
    }

    [Fact]
    public void ADraggedGroundSeatGivesItsHeightAndDepth()
    {
        // At rotation 0, (0, 0.2, −0.1) from a mark at (1, 1, 1) is 0.2 − 0 up and 0.1 back.
        var (height, depth) = SeatPlace.FromPoint(
            new Vector3(1f, 1f, 1f),
            0f,
            SeatKind.Ground,
            new Vector3(1f, 1.2f, 0.9f)
        );

        Assert.Equal(0.2f, height, Yalms);
        Assert.Equal(0.1f, depth, Yalms);
    }

    [Fact]
    public void TheLimitsAreOrdered()
    {
        Assert.True(SeatPlace.MinHeight < 0f && 0f < SeatPlace.MaxHeight);
        Assert.True(SeatPlace.MinDepth < 0f && 0f < SeatPlace.MaxDepth);
    }

    [Theory]
    // The chair's poses are 95 and 96: pose 0 is the sit's own loop, 1 and 2 the poses, and 3 is past the game's count, so the sit.
    [InlineData(0, Sit)]
    [InlineData(1, ChairPose1)]
    [InlineData(2, ChairPose2)]
    [InlineData(3, Sit)]
    [InlineData(-1, Sit)]
    public void APoseIsHeldByItsEmoteOrTheSit(int pose, uint emote) => Assert.Equal(emote, ChairSeat.EmoteFor(pose));

    [Theory]
    // The chair has two poses, so the game holds pose 1 or 2 as itself and anything else as the sit's own loop, 0.
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    [InlineData(-1, 0)]
    public void TheGameHoldsAPoseItHasOrTheSitsOwnLoop(int pose, int held) =>
        Assert.Equal(held, ChairSeat.PoseOf(pose));

    private static readonly Gen<(Vector3 Mark, float Rotation, SeatKind Kind, float Height, float Depth)> AnySeat =
        Gen.Select(
            Gen.Float[-30f, 30f],
            Gen.Float[-5f, 5f],
            Gen.Float[-30f, 30f],
            Gen.Float[-MathF.PI, MathF.PI],
            Gen.Bool,
            Gen.Float[SeatPlace.MinHeight, SeatPlace.MaxHeight],
            Gen.Float[SeatPlace.MinDepth, SeatPlace.MaxDepth],
            (x, y, z, rotation, chair, height, depth) =>
                (new Vector3(x, y, z), rotation, chair ? SeatKind.Chair : SeatKind.Ground, height, depth)
        );

    [Fact]
    [Trait("Category", "Property")]
    public void FromPointInvertsPoint() =>
        AnySeat.Sample(
            seat =>
            {
                var (mark, rotation, kind, height, depth) = seat;

                var (gotHeight, gotDepth) = SeatPlace.FromPoint(
                    mark,
                    rotation,
                    kind,
                    SeatPlace.Point(mark, rotation, new ActorSitting(kind, 0, height, depth))
                );

                Assert.Equal(height, gotHeight, 1e-3f);
                Assert.Equal(depth, gotDepth, 1e-3f);
            },
            print: Kept<(Vector3 Mark, float Rotation, SeatKind Kind, float Height, float Depth)>(seat =>
                $"{seat.Mark} {seat.Rotation:R} {seat.Kind} {seat.Height:R} {seat.Depth:R}"
            )
        );
}
