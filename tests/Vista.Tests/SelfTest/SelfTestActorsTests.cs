#if DEBUG
using System.Numerics;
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

    private static readonly Vector3 Anchor = new(10f, 0f, 0f);

    private static int Namesakes(
        string? leadWorld,
        string name,
        string? world,
        float away,
        string partner = "partner"
    ) =>
        SelfTestActors.Namesakes(
            [("lead", "Me", leadWorld, Anchor), ("other", name, world, Anchor + new Vector3(0f, 0f, away))],
            "lead",
            partner,
            Anchor
        );

    // The layout reaches 6 yalms from the anchor.
    [Theory]
    [InlineData("Home", "Me", "Home", 6f, 1)]
    [InlineData("Home", "Me", "Home", 6.01f, 0)]
    [InlineData("Home", "Me", "Away", 1f, 0)]
    [InlineData("Home", "Me", null, 1f, 0)]
    [InlineData("Home", "You", "Home", 1f, 0)]
    [InlineData(null, "Me", "Home", 1f, 1)]
    public void ANamesakeIsOneAShotCouldTakeForTheLead(
        string? leadWorld,
        string name,
        string? world,
        float away,
        int expected
    ) => Assert.Equal(expected, Namesakes(leadWorld, name, world, away));

    [Fact]
    public void ThePartnerIsNoNamesake() => Assert.Equal(0, Namesakes("Home", "Me", "Home", 1f, partner: "other"));
}
#endif
