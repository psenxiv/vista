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
}
