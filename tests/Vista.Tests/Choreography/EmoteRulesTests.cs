using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class EmoteRulesTests
{
    [Fact]
    public void AnEmoteIsReadAsTheGameHasIt() =>
        Assert.Equal(
            new GameEmote(1, "Wave", 600, 0, Loops: false),
            Read(name: "Wave", key: "emote/hello", intro: 0, loopsMode: false)
        );

    [Fact]
    public void ALoopingEmoteWithAnOpeningIsOffered() =>
        Assert.Equal(
            new GameEmote(1, "Sit", 600, 601, Loops: true),
            Read(name: "Sit", key: "emote/sit_loop", intro: 601, loopsMode: true)
        );

    [Fact]
    public void AnEmotePlayedOnceAfterAnOpeningIsntOffered() =>
        Assert.Null(Read(name: "Bow", key: "emote/bow", intro: 601, loopsMode: false));

    [Fact]
    public void AFacialExpressionIsntOffered() =>
        Assert.Null(Read(name: "Smile", key: "facial/pose/smile", intro: 0, loopsMode: false));

    [Theory]
    [InlineData("facial/pose/smile", true)]
    [InlineData("emote/laugh", false)]
    public void AnExpressionIsTellableByItsKey(string key, bool expression) =>
        Assert.Equal(expression, EmoteRules.IsExpression(key));

    [Fact]
    public void AnEmoteWithNoNameIsntOffered() =>
        Assert.Null(Read(name: "", key: "emote/hello", intro: 0, loopsMode: false));

    [Fact]
    public void AnEmoteInAModeThatCantBeLeftIsntOffered() =>
        Assert.Null(
            EmoteRules.Read(1, "Ride", "emote/ride", 600, 0, modeAllowed: false, loopsMode: false, drawsWeapon: false)
        );

    [Theory]
    // pose03_loop is the third: "Idle Pose 3", with its leading zero dropped, and looping though it has no looping mode.
    [InlineData("emote/pose03_loop", "Idle Pose 3")]
    [InlineData("emote/pose12_loop", "Idle Pose 12")]
    [InlineData("emote/pose0_loop", "Idle Pose 0")]
    // b_pose01_loop is the game's one idle pose with the weapon drawn.
    [InlineData("emote/b_pose01_loop", "Weapon Idle Pose 1")]
    public void AnIdlePoseIsNamedForItsNumberAndLoops(string key, string name)
    {
        var emote = Read(name: "", key: key, intro: 601, loopsMode: false);
        Assert.NotNull(emote);
        Assert.Equal(name, emote.Name);
        Assert.True(emote.Loops);
    }

    [Theory]
    // Only the whole key is an idle pose's.
    [InlineData("emote/pose03")]
    [InlineData("emote/pose_loop")]
    [InlineData("other/pose03_loop")]
    // Seated (s_), on the ground (j_) and lying (l_) poses aren't offered yet.
    [InlineData("emote/s_pose01_loop")]
    [InlineData("emote/j_pose01_loop")]
    [InlineData("emote/l_pose01_loop")]
    public void AnythingElseKeepsItsOwnName(string key) =>
        Assert.Equal("Pose", Read(name: "Pose", key: key, intro: 0, loopsMode: false)?.Name);

    [Theory]
    [InlineData(true, "emote/draw", WeaponChange.Draws)]
    [InlineData(false, "event/event_bt_deactive", WeaponChange.Sheathes)]
    [InlineData(false, "emote/hello", WeaponChange.None)]
    [InlineData(false, "emote/b_pose01_loop", WeaponChange.Draws)]
    [InlineData(false, "emote/pose01_loop", WeaponChange.None)]
    public void TheWeaponIsDrawnOrPutAway(bool draws, string key, WeaponChange weapon) =>
        Assert.Equal(
            weapon,
            EmoteRules.Read(1, "Some", key, 600, 0, modeAllowed: true, loopsMode: false, drawsWeapon: draws)?.Weapon
        );

    [Fact]
    public void AnEmoteWithAVersionForNoTargetPlaysThatVersion()
    {
        // The game's All Saints' Charm: row 267 plays emote_sp/sp53 (timeline 8104) at a target, and row 268
        // plays emote_sp/sp53_no_target (timeline 8105) with none.
        var charm = new GameEmote(267, "All Saints' Charm", 8104, 0, false);
        string? asked = null;
        var played = EmoteRules.WithoutTarget(
            charm,
            "emote_sp/sp53",
            key =>
            {
                asked = key;
                return (268, 8105);
            }
        );
        Assert.Equal("emote_sp/sp53_no_target", asked);
        Assert.Equal(new GameEmote(267, "All Saints' Charm", 8105, 0, false) { Plays = 268, AimedMain = 8104 }, played);
    }

    [Fact]
    public void AnEmoteWithNoVersionForNoTargetPlaysItself()
    {
        var wave = new GameEmote(16, "Wave", 600, 0, false);
        var played = EmoteRules.WithoutTarget(wave, "emote/hello", _ => null);
        Assert.Same(wave, played);
        Assert.Equal(16u, played.Plays);
    }

    [Fact]
    public void WithoutTargetKeepsTheTargetedVersion()
    {
        // Made-up values: Snowball row 86 with main 600 at a target, and its no-target row 87 with main 601.
        var snowball = new GameEmote(86, "Snowball", 600, 0, false);
        var played = EmoteRules.WithoutTarget(snowball, "emote/snowball", _ => (87, 601));
        Assert.Equal(87u, played.Plays);
        Assert.Equal((ushort)601, played.Main);
        Assert.Equal((ushort)600, played.AimedMain);
        Assert.Equal((86u, (ushort)600), played.Version(aimed: true));
        Assert.Equal((87u, (ushort)601), played.Version(aimed: false));
    }

    [Fact]
    public void NoSeparateVersionMeansBothAreTheSame()
    {
        var wave = new GameEmote(16, "Wave", 600, 0, false);
        Assert.Equal((16u, (ushort)600), wave.Version(aimed: true));
        Assert.Equal((16u, (ushort)600), wave.Version(aimed: false));
    }

    private static GameEmote? Read(string name, string key, ushort intro, bool loopsMode) =>
        EmoteRules.Read(1, name, key, 600, intro, modeAllowed: true, loopsMode, drawsWeapon: false);
}
