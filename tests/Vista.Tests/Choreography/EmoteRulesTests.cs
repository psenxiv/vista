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
            EmoteRules.Read(
                1,
                "Ride",
                "emote/ride",
                600,
                0,
                mode: 0,
                modeAllowed: false,
                loopsMode: false,
                drawsWeapon: false
            )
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
    // Lying poses (l_) aren't a seat's.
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
            EmoteRules
                .Read(1, "Some", key, 600, 0, mode: 0, modeAllowed: true, loopsMode: false, drawsWeapon: draws)
                ?.Weapon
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
                return (268, 8105, 0, 0);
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
        var played = EmoteRules.WithoutTarget(snowball, "emote/snowball", _ => (87, 601, 0, 0));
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

    [Theory]
    // The game's Sit (mode 2) and Sit on Ground (mode 1), and their Stand Ups, are known but not offered.
    [InlineData(2u)]
    [InlineData(1u)]
    public void AnEmoteInASeatsModeIsKnownButNotOffered(uint mode)
    {
        var sit = Read(name: "Sit", key: "emote/sit", intro: 601, loopsMode: true, mode: mode);

        Assert.NotNull(sit);
        Assert.Equal("Sit", sit.Name);
        Assert.False(sit.Offered);
    }

    [Theory]
    [InlineData(0u)]
    // Mode 3 is lying down, not a seat.
    [InlineData(3u)]
    public void AnEmoteInAnotherModeIsOffered(uint mode) =>
        Assert.True(Read(name: "Wave", key: "emote/hello", intro: 0, loopsMode: false, mode: mode)?.Offered);

    [Theory]
    [InlineData("emote/s_pose01_loop", SeatKind.Chair, 1)]
    [InlineData("emote/s_pose04_loop", SeatKind.Chair, 4)]
    [InlineData("emote/j_pose03_loop", SeatKind.Ground, 3)]
    public void ASeatedPoseIsTellableByItsKey(string key, SeatKind kind, int number) =>
        Assert.Equal((kind, number), EmoteRules.SeatPose(key));

    [Theory]
    [InlineData("emote/pose01_loop")]
    [InlineData("emote/l_pose01_loop")]
    [InlineData("emote/s_pose01")]
    [InlineData("emote/s_pose_loop")]
    [InlineData("other/s_pose01_loop")]
    public void AnythingElseIsntASeatedPose(string key) => Assert.Null(EmoteRules.SeatPose(key));

    [Fact]
    public void ANamelessSeatedPoseIsKnownByANameOfItsOwnButNotOffered()
    {
        // The game's chair pose 2 (emote 96) and ground pose 2 (emote 98) have no names, an opening and a looping mode.
        var chair = Read(name: "", key: "emote/s_pose02_loop", intro: 601, loopsMode: true, mode: 2);
        var ground = Read(name: "", key: "emote/j_pose02_loop", intro: 601, loopsMode: true, mode: 1);

        Assert.NotNull(chair);
        Assert.NotNull(ground);
        Assert.False(chair.Offered);
        Assert.False(ground.Offered);
        Assert.NotEqual("", chair.Name);
        Assert.NotEqual(chair.Name, ground.Name);
        Assert.NotEqual(
            chair.Name,
            Read(name: "", key: "emote/s_pose01_loop", intro: 601, loopsMode: true, mode: 2)?.Name
        );
    }

    [Fact]
    public void AnEmoteHasNoSeatedVersionUnlessGivenOne()
    {
        var wave = new GameEmote(16, "Wave", 600, 0, false);

        Assert.Equal((ushort)0, wave.SeatedMain(SeatKind.Chair, aimed: false));
        Assert.Equal((ushort)0, wave.SeatedMain(SeatKind.Ground, aimed: true));
    }

    [Theory]
    [InlineData(0, 0, 0, 0, false)]
    [InlineData(701, 0, 0, 0, true)]
    [InlineData(0, 702, 0, 0, true)]
    [InlineData(0, 0, 801, 0, true)]
    [InlineData(0, 0, 0, 802, true)]
    public void AnEmoteHasASeatedVersionWhenAnyOfItsFourHasATimeline(
        int chair,
        int ground,
        int aimedChair,
        int aimedGround,
        bool expected
    )
    {
        var emote = new GameEmote(16, "Cheer", 600, 0, false)
        {
            ChairMain = (ushort)chair,
            GroundMain = (ushort)ground,
            AimedChairMain = (ushort)aimedChair,
            AimedGroundMain = (ushort)aimedGround,
        };

        Assert.Equal(expected, emote.HasSeated);
    }

    [Fact]
    public void ASeatedVersionIsTheKindsAimedOrNot()
    {
        // Made-up mains: 701 and 702 for the chair and the ground with no target, 801 and 802 aimed.
        var cheer = new GameEmote(16, "Cheer", 600, 0, false)
        {
            ChairMain = 701,
            GroundMain = 702,
            AimedChairMain = 801,
            AimedGroundMain = 802,
        };

        Assert.Equal((ushort)701, cheer.SeatedMain(SeatKind.Chair, aimed: false));
        Assert.Equal((ushort)702, cheer.SeatedMain(SeatKind.Ground, aimed: false));
        Assert.Equal((ushort)801, cheer.SeatedMain(SeatKind.Chair, aimed: true));
        Assert.Equal((ushort)802, cheer.SeatedMain(SeatKind.Ground, aimed: true));
    }

    [Fact]
    public void AVersionsTimelinesAreItsRowsMainAndOpeningAndASeatedOneHasNoOpening()
    {
        // Made-up values: Cheer row 16 (main 600, opening 590, aimed main 605) plays row 17 with no target; its chair mains are 701 and 801 aimed.
        var cheer = new GameEmote(16, "Cheer", 600, 590, false)
        {
            Plays = 17,
            AimedMain = 605,
            ChairMain = 701,
            AimedChairMain = 801,
        };

        Assert.Equal((17u, (ushort)600, (ushort)590), cheer.Timelines(new EmoteVersion(16, false)));
        Assert.Equal((16u, (ushort)605, (ushort)590), cheer.Timelines(new EmoteVersion(16, true)));
        Assert.Equal((17u, (ushort)701, (ushort)0), cheer.Timelines(new EmoteVersion(16, false, SeatKind.Chair)));
        Assert.Equal((16u, (ushort)801, (ushort)0), cheer.Timelines(new EmoteVersion(16, true, SeatKind.Chair)));
    }

    [Fact]
    public void WithoutTargetTakesTheSeatedVersionsOfTheVersionForNoTarget()
    {
        // Made-up values: Snowball row 86 with chair and ground mains 610 and 620, its no-target row 87 with 611 and 621.
        var snowball = new GameEmote(86, "Snowball", 600, 0, false)
        {
            ChairMain = 610,
            GroundMain = 620,
            AimedChairMain = 610,
            AimedGroundMain = 620,
        };

        var played = EmoteRules.WithoutTarget(snowball, "emote/snowball", _ => (87, 601, 611, 621));

        Assert.Equal((ushort)611, played.SeatedMain(SeatKind.Chair, aimed: false));
        Assert.Equal((ushort)621, played.SeatedMain(SeatKind.Ground, aimed: false));
        Assert.Equal((ushort)610, played.SeatedMain(SeatKind.Chair, aimed: true));
        Assert.Equal((ushort)620, played.SeatedMain(SeatKind.Ground, aimed: true));
    }

    [Theory]
    [InlineData(SeatKind.Chair, 2u)]
    [InlineData(SeatKind.Ground, 1u)]
    public void EachKindOfSeatHasItsMode(SeatKind kind, uint mode) => Assert.Equal(mode, EmoteRules.ModeOf(kind));

    private static GameEmote? Read(string name, string key, ushort intro, bool loopsMode, uint mode = 0) =>
        EmoteRules.Read(1, name, key, 600, intro, mode, modeAllowed: true, loopsMode, drawsWeapon: false);
}
