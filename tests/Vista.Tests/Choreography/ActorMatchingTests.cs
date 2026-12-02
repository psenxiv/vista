using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class ActorMatchingTests
{
    private static readonly ActorCharacter Ana = new("Ana", 40, CharacterKind.Player, 0, 0, 1);
    private static readonly ActorCharacter Bo = new("Bo", 40, CharacterKind.Player, 0, 0, 1);

    [Fact]
    public void EachRowIsGivenTheCharacterWithTheirNameWorldAndKind()
    {
        // Bo's row first and Ana's second; Ana stands first in the table and Bo second.
        var pairs = ActorMatching.Pair([(Bo, 0), (Ana, 0)], [Seen(Ana), Seen(Bo)]);
        Assert.Equal([(0, 1), (1, 0)], pairs);
    }

    [Fact]
    public void TwoOfOneNameKeepTheirOrderInTheTable()
    {
        // The row last at index 205 is listed first, the one last at 203 second: the one at 203 comes first in the table, so takes the first Ana.
        var pairs = ActorMatching.Pair([(Ana, 205), (Ana, 203)], [Seen(Ana), Seen(Ana)]);
        Assert.Equal([(1, 0), (0, 1)], pairs);
    }

    [Fact]
    public void ACharacterIsGivenToOneRowOnly()
    {
        var pairs = ActorMatching.Pair([(Ana, 0), (Ana, 1)], [Seen(Ana)]);
        Assert.Equal([(0, 0)], pairs);
    }

    [Fact]
    public void ACharacterAnotherRowHasIsSkipped()
    {
        var pairs = ActorMatching.Pair([(Ana, 0)], [Seen(Ana) with { Taken = true }, Seen(Ana)]);
        Assert.Equal([(0, 1)], pairs);
    }

    [Fact]
    public void AnUndrawnCharacterIsClaimedButNotPaired()
    {
        // The first Ana isn't drawn: she's the first row's all the same, so the second row takes the second Ana and the first waits.
        var pairs = ActorMatching.Pair([(Ana, 0), (Ana, 1)], [Seen(Ana) with { Drawn = false }, Seen(Ana)]);
        Assert.Equal([(1, 1)], pairs);
    }

    [Theory]
    // Another world, another kind.
    [InlineData(41, CharacterKind.Player)]
    [InlineData(40, CharacterKind.EventNpc)]
    public void AnotherWorldOrKindIsntThem(int world, CharacterKind kind)
    {
        var other = Ana with { World = (ushort)world, Kind = kind };
        Assert.Empty(ActorMatching.Pair([(Ana, 0)], [Seen(other)]));
    }

    [Fact]
    public void TheRaceIndexAndTerritoryDontCount()
    {
        var seen = Ana with { Race = 201, Index = 230, Territory = 9 };
        Assert.Equal([(0, 0)], ActorMatching.Pair([(Ana, 0)], [Seen(seen)]));
    }

    private static ActorCandidate Seen(ActorCharacter who) => new(who, Drawn: true, Taken: false);
}
