using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class EmoteSearchTests
{
    private static readonly string[] Names = ["Ball Dance", "Dance", "Dance Off", "Sundance", "Wave"];

    [Theory]
    // The exact name, then what starts with it, then the rest.
    [InlineData("dance", new[] { "Dance", "Dance Off", "Ball Dance", "Sundance" })]
    [InlineData("DAN", new[] { "Dance", "Dance Off", "Ball Dance", "Sundance" })]
    [InlineData("ball", new[] { "Ball Dance" })]
    [InlineData("xyz", new string[0])]
    [InlineData("", new[] { "Ball Dance", "Dance", "Dance Off", "Sundance", "Wave" })]
    public void TheBestMatchesComeFirst(string text, string[] found) =>
        Assert.Equal(found, EmoteSearch.Of(Names, name => name, text));

    [Fact]
    public void TheExactNameComesBeforeOneGivenFirstThatStartsWithIt() =>
        Assert.Equal(["Dance", "Dance Off"], EmoteSearch.Of(["Dance Off", "Dance"], name => name, "dance"));

    [Theory]
    // "o": Ouch starts with it, None only contains it. "e": Endure starts with it; None and Smile contain it, None given first.
    // "": everything starts with it, so the order given, None first. "none": None alone.
    [InlineData("o", new[] { "Ouch", "None" })]
    [InlineData("e", new[] { "Endure", "None", "Smile" })]
    [InlineData("", new[] { "None", "Ouch", "Endure", "Smile" })]
    [InlineData("none", new[] { "None" })]
    public void OneGivenFirstIsRankedWithTheRest(string text, string[] found) =>
        Assert.Equal(found, EmoteSearch.Of("None", ["Ouch", "Endure", "Smile"], name => name, text));
}
