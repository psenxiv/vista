#if DEBUG
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestActorsTests
{
    private static readonly string[] InGpose = ["Other (201)", "Me (202)", "Me (203)"];

    private static bool IsPlayer(string character) => character.StartsWith("Me", StringComparison.Ordinal);

    // Nobody chosen, or someone who has left, gives the first copy of the player.
    [Theory]
    [InlineData(null, "Me (202)")]
    [InlineData("Me (203)", "Me (203)")]
    [InlineData("Other (201)", "Other (201)")]
    [InlineData("Gone (204)", "Me (202)")]
    public void TheLeadIsTheOneChosenOrTheFirstCopyOfThePlayer(string? chosen, string expected) =>
        Assert.Equal(expected, SelfTestActors.Lead(InGpose, chosen, IsPlayer));

    [Fact]
    public void ThereIsNoLeadWhenThePlayerIsNotInGpose() =>
        Assert.Null(SelfTestActors.Lead(["Other (201)"], null, IsPlayer));

    [Theory]
    [InlineData(null, null)]
    [InlineData("Other (201)", "Other (201)")]
    [InlineData("Me (202)", null)]
    [InlineData("Gone (204)", null)]
    public void ThePartnerIsTheOneChosenUnlessTheyAreTheLeadOrGone(string? chosen, string? expected) =>
        Assert.Equal(expected, SelfTestActors.Partner(InGpose, chosen, lead: "Me (202)"));
}
#endif
