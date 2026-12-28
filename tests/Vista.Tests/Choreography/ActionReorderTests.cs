using Vista.Core.Choreography;
using Vista.Core.Display;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

/// <summary>Carrying a block to another place in the order. A run of Wave is 1.5 s, and n of them tell the blocks apart.</summary>
public class ActionReorderTests
{
    private const bool Before = false;
    private const bool After = true;

    /// <summary>Carries <paramref name="action"/> beside <paramref name="other"/>, and asserts how many waves each block then is, 0 for an open emote.</summary>
    private static ActorSchedule Carry(ActorSchedule s, int action, int other, bool after, params int[] waves)
    {
        var (actor, index) = ActionEditing.Reorder(s, action, new TimelineSlot(other, after));
        Assert.Equal(waves, actor.Actions.Select(Waves));
        Assert.Equal(Waves(s.Actor.Actions[action]), Waves(actor.Actions[index]));
        return s.With(actor);

        static int Waves(ActorAction a) => a is EmoteAction { Length: EmoteLength.Times { Count: var n } } ? n : 0;
    }

    [Fact]
    public void BeforeAnotherItTakesItsStartAndHasItJoined()
    {
        // The second of two that touch, 2 to 3.5 and 3.5 to 6.5, goes first.
        var s = Carry(Schedule([Waves(1, start: 2.0), Waves(2)]), 1, 0, Before, 2, 1);

        StartsAre(s.Actor, 2.0, null);
        BlockIs(s, 1, 5.0, 6.5);
    }

    [Fact]
    public void AfterAnotherItIsJoinedAndTheNextTakesItsStart()
    {
        var s = Carry(Schedule([Waves(1, start: 2.0), Waves(2)]), 0, 1, After, 2, 1);

        StartsAre(s.Actor, 2.0, null);
        BlockIs(s, 1, 5.0, 6.5);
    }

    [Fact]
    public void TheNextTakesTheStartItWasDrawnAtAndIsJoinedWhereThatTouches()
    {
        // The second wants 1 and is drawn at 3, so that's where the third begins, as the first ends.
        var s = Carry(Schedule([Waves(2, start: 0.0), Waves(1, start: 1.0), Waves(3)]), 1, 2, After, 2, 3, 1);

        StartsAre(s.Actor, 0.0, null, null);
    }

    [Fact]
    public void ThoseItPushesFurtherAlongAreJoinedToo()
    {
        // 0 to 1.5, 6 s to 7.5 and 3 s to 10.5, past the 8 the last wants.
        var s = Schedule([Waves(1, start: 0.0), Waves(2, start: 3.0), Waves(1, start: 8.0), Waves(4, start: 20.0)]);

        StartsAre(Carry(s, 3, 0, After, 1, 4, 2, 1).Actor, 0.0, null, null, null);
    }

    [Fact]
    public void FromTheMiddleOfAChainTheRestCloseUp()
    {
        var s = Carry(Schedule([Waves(1, start: 0.0), Waves(2), Waves(3)]), 1, 2, After, 1, 3, 2);

        // 0 to 1.5, to 6 and to 9.
        StartsAre(s.Actor, 0.0, null, null);
        BlockIs(s, 2, 6.0, 9.0);
    }

    [Fact]
    public void WhereItWouldStartIsReadFromTheNewOrder() =>
        // Waves of 1.5, 3 and 4.5 s from 0: with the second carried last, the third closes up to 1.5 and ends at 6.
        Assert.Equal(
            6.0,
            ActionEditing.StartReordered(
                Schedule([Waves(1, start: 0.0), Waves(2), Waves(3)]),
                1,
                new TimelineSlot(2, After)
            ),
            1e-9
        );

    [Theory]
    // In the gap between 1.5 and 10, after the one it begins with it's joined to it, and before the one it ends with it takes its start.
    [InlineData(0, After, null, 10.0)]
    [InlineData(1, Before, 10.0, null)]
    public void InAGapItGoesToTheBlockItIsPutBeside(int other, bool after, double? start, double? next)
    {
        var s = Schedule([Waves(1, start: 0.0), Waves(2, start: 10.0), Waves(3, start: 20.0)]);

        StartsAre(Carry(s, 2, other, after, 1, 3, 2).Actor, 0.0, start, next);
    }

    [Fact]
    public void OneThatWasOnItsOwnLeavesTheNextWhereItIs() =>
        StartsAre(Carry(Schedule([Waves(1, start: 0.0), Waves(2, start: 10.0)]), 0, 1, After, 2, 1).Actor, 10.0, null);

    [Fact]
    public void BeforeAnOpenEmoteItHasThatJoined()
    {
        // The case that squashed the emote: 0 to 6 open, and the one after carried in front of it.
        var s = Carry(Schedule([Open(start: 0.0), Waves(2, start: 6.0)]), 1, 0, Before, 2, 0);

        StartsAre(s.Actor, 0.0, null);
        Assert.True(s.Endless);
    }

    [Fact]
    public void AfterAnEndlessEmoteItStartsAsTheFirstRunEnds()
    {
        // Without the first, 3 s, the emote is 0 on and its first run ends at 1.5.
        var s = Carry(Schedule([Waves(2, start: 0.0), Open()]), 0, 1, After, 0, 2);

        StartsAre(s.Actor, 0.0, 1.5);
    }

    [Fact]
    public void AfterAnOpenEmoteThatEndsItStartsThere()
    {
        // The emote is 0 to 6; the one it made way for touches it, and is joined.
        var s = Schedule([Open(start: 0.0), Waves(1, start: 6.0), Waves(2)]);

        StartsAre(Carry(s, 2, 0, After, 0, 2, 1).Actor, 0.0, 6.0, null);
    }

    [Theory]
    // Before one drawn at 10 it takes that start, and its first run of 1.5 s is given room.
    [InlineData(Before, 10.0, 11.5)]
    // After one that ends at 1.5 it lasts until the next.
    [InlineData(After, null, 10.0)]
    public void AnOpenEmoteGivesTheNextItsOwnStart(bool after, double? start, double next)
    {
        var s = Schedule([Waves(1, start: 0.0), Waves(2, start: 10.0), Open()]);

        StartsAre(Carry(s, 2, after ? 0 : 1, after, 1, 0, 2).Actor, 0.0, start, next);
    }

    [Theory]
    [InlineData(0, After)]
    [InlineData(2, Before)]
    [InlineData(1, Before)]
    [InlineData(1, After)]
    public void AtItsOwnPlaceNothingChanges(int other, bool after)
    {
        var s = Schedule([Waves(1, start: 0.0), Waves(2, start: 10.0), Waves(3, start: 20.0)]);

        var (actor, index) = ActionEditing.Reorder(s, 1, new TimelineSlot(other, after));

        Assert.Same(s.Actor, actor);
        Assert.Equal(1, index);
    }

    [Fact]
    public void AnOpenEmotePushedByTheOneCarriedKeepsItsFirstRun()
    {
        // Four waves, 6 s, go before an open emote of 0 to 6, after which is one at 6: the emote is 6 to 7.5.
        var s = Carry(Schedule([Open(start: 0.0), Waves(2, start: 6.0), Waves(4)]), 2, 0, Before, 4, 0, 2);

        StartsAre(s.Actor, 0.0, null, 7.5);
        BlockIs(s, 1, 6.0, 7.5);
    }

    [Fact]
    public void AnOpenEmoteFurtherAlongKeepsItsFirstRunToo()
    {
        // 0 to 1.5 and then 6 s, which leave the open emote at 7.5 and what's after it at 9.
        var s = Schedule([Waves(1, start: 0.0), Open(), Waves(2, start: 6.0), Waves(4)]);

        var carried = Carry(s, 3, 0, After, 1, 4, 0, 2);

        BlockIs(carried, 2, 7.5, 9.0);
        BlockIs(carried, 3, 9.0, 12.0);
    }

    [Fact]
    public void AnOpenEmoteCutShortStaysAsShort()
    {
        // It lasts 1 s, from 0 to 1, and after the 3 s put before it, from 3 to 4.
        var s = Carry(Schedule([Open(start: 0.0), Waves(1, start: 1.0), Waves(2)]), 2, 0, Before, 2, 0, 1);

        BlockIs(s, 1, 3.0, 4.0);
    }

    [Fact]
    public void ABlockPushedByTheOneCarriedIsJoinedToIt()
    {
        // 0 to 1.5, then 6 s to 7.5, past the 3 the next wants.
        var s = Schedule([Waves(1, start: 0.0), Waves(2, start: 3.0), Waves(4)]);

        StartsAre(Carry(s, 2, 0, After, 1, 4, 2).Actor, 0.0, null, null);
    }

    [Fact]
    public void AMoveIsCarriedAsAnEmoteIs()
    {
        // 2 s to the first mark and 2 s on. The other way round it's 4 s to the second and 2 s back.
        var s = Schedule([Walk(0f, 0f, 4f, start: 0.0), Walk(0f, 0f, 8f), Waves(1)]);

        var carried = s.With(ActionEditing.Reorder(s, 1, new TimelineSlot(0, Before)).Actor);

        StartsAre(carried.Actor, 0.0, null, null);
        BlockIs(carried, 0, 0.0, 4.0);
        BlockIs(carried, 1, 4.0, 6.0);
    }

    [Fact]
    public void AnOpenEmoteCarriedLastIsEndless()
    {
        var s = Carry(Schedule([Open(start: 0.0), Waves(1, start: 6.0)]), 0, 1, After, 1, 0);

        StartsAre(s.Actor, 6.0, null);
        Assert.True(s.Endless);
    }

    [Fact]
    public void AnOpenEmoteCutShortStaysAsShortAfterTwoThatSwap()
    {
        // 1.5 s and 3 s before it, and it lasts 1 s from 4.5.
        var s = Schedule([Waves(1, start: 0.0), Waves(2), Open(), Waves(3, start: 5.5)]);

        StartsAre(Carry(s, 0, 1, After, 2, 1, 0, 3).Actor, 0.0, null, null, 5.5);
    }
}
