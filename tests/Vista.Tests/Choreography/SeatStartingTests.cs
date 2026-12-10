using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

/// <summary>How a character is put as an emote starts: times come from <see cref="ChoreographyFixtures.SeatedRuns"/>.</summary>
public class SeatStartingTests
{
    /// <summary>What an actor at the origin with <paramref name="actions"/> and sitting flags <paramref name="flags"/> does at <paramref name="time"/>.</summary>
    private static ActorDirection At(
        double time,
        ActorAction[] actions,
        params (double Time, ActorSitting Sitting)[] flags
    ) => ActorDirection.At(Seated(Sitting(new Actor(Vector3.Zero, 0f, actions), flags)), time, SeatedEmotes, Seats);

    // Wave on a chair from 0, its chair version under way at 1.0.
    private static ActorDirection SeatedWave => At(1.0, [Waves(1)], (0.0, OnChair));

    [Theory]
    // In the seat already, the pose is held whatever the sit-downs so far.
    [InlineData(true, 0, SeatStart.Pose)]
    [InlineData(true, 2, SeatStart.Pose)]
    // Not seated, they're sat down twice, and then the emote plays as they are.
    [InlineData(false, 0, SeatStart.SitDown)]
    [InlineData(false, 1, SeatStart.SitDown)]
    [InlineData(false, 2, SeatStart.PoseUnseated)]
    [InlineData(false, 3, SeatStart.PoseUnseated)]
    public void AnEmotePlayedSeatedPosesOrSitsDownFirst(bool sitting, int satDown, SeatStart expected) =>
        Assert.Equal(expected, SeatStarting.Of(SeatedWave, sitting, satDown));

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    [InlineData(false, 2)]
    public void TheSitItselfStartsAgainThroughStanding(bool sitting, int satDown)
    {
        // With nothing to play, the chair's sit stands in from the flag at 0.
        var sit = At(1.0, [], (0.0, OnChair));

        Assert.Equal(Sit, sit.Emote?.Id);
        Assert.Equal(SeatStart.Resit, SeatStarting.Of(sit, sitting, satDown));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEmotePlayedStandingStands(bool sitting)
    {
        // Bow has no chair version, so it plays standing from 0 to 1.5.
        var bow = At(1.0, [new EmoteAction(0.0, Bow, new EmoteLength.Times(1))], (0.0, OnChair));

        Assert.Null(bow.Seated);
        Assert.Equal(SeatStart.Stand, SeatStarting.Of(bow, sitting, 0));
    }

    [Fact]
    public void AStandUpStands()
    {
        // The stand-up from the Standing flag at 1.0 runs 1.25 s, its old seat still under it but nothing held.
        var rising = At(1.5, [], (0.0, OnChair), (1.0, ActorSitting.Standing));

        Assert.True(rising.StandsUp);
        Assert.NotNull(rising.Seated);
        Assert.Equal(SeatStart.Stand, SeatStarting.Of(rising, true, 0));
    }
}
