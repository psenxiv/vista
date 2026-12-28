#if DEBUG
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestPrerequisitesTests
{
    /// <summary>Everything as a run needs it.</summary>
    private static readonly SelfTestReadings Ready = new(
        InGpose: true,
        CameraMode.Off,
        LeadReady: true,
        PartnerReady: true,
        LeadY: 10f,
        UnderLead: 10f,
        [("Lead's start", 10f), ("Lead's mark 1", 10f)],
        Namesakes: 0,
        Stopped: false
    );

    private static bool LevelGround(SelfTestReadings read) =>
        SelfTestPrerequisites.Of(read).Single(p => p.Label == "Level ground").Met;

    [Fact]
    public void EachPrerequisiteHasItsLabelAndWhatARedOneSaysInOrder()
    {
        SelfTestPrerequisite[] expected =
        [
            new("GPose", true, "Enter GPose"),
            new("Mode Off", true, "Go to Off"),
            new("Lead set", true, "Pick a lead"),
            new("Partner set", true, "Pick a partner"),
            new("Level ground", true, "Stand on level ground"),
            new("Name unique", true, "Another character has the lead's name"),
            new("Vista running", true, "Reload Vista"),
        ];

        Assert.Equal(expected, SelfTestPrerequisites.Of(Ready));
        Assert.True(SelfTestPrerequisites.AllMet(SelfTestPrerequisites.Of(Ready)));
    }

    public static TheoryData<SelfTestReadings, string> Unmet =>
        new()
        {
            { Ready with { InGpose = false }, "GPose" },
            { Ready with { Mode = CameraMode.View }, "Mode Off" },
            { Ready with { Mode = CameraMode.Editing }, "Mode Off" },
            { Ready with { Mode = CameraMode.Live }, "Mode Off" },
            { Ready with { LeadReady = false }, "Lead set" },
            { Ready with { PartnerReady = false }, "Partner set" },
            { Ready with { UnderLead = null }, "Level ground" },
            { Ready with { Namesakes = 1 }, "Name unique" },
            { Ready with { Stopped = true }, "Vista running" },
        };

    [Theory]
    [MemberData(nameof(Unmet))]
    public void OneThingMissingTurnsOnlyItsOwnLightRed(SelfTestReadings read, string label)
    {
        var prerequisites = SelfTestPrerequisites.Of(read);

        Assert.Equal([label], prerequisites.Where(p => !p.Met).Select(p => p.Label));
        Assert.False(SelfTestPrerequisites.AllMet(prerequisites));
    }

    // The lead is at 10, so 10.29 and 9.71 are inside the 0.3 yalms allowed at a start or mark.
    [Theory]
    [InlineData(10.29f, true)]
    [InlineData(9.71f, true)]
    [InlineData(10.31f, false)]
    [InlineData(9.69f, false)]
    [InlineData(null, false)]
    public void GroundIsLevelWhenEveryPlaceIsNearTheLeadsHeight(float? mark, bool met) =>
        Assert.Equal(met, LevelGround(Ready with { Places = [("Lead's start", 10f), ("Lead's mark 1", mark)] }));

    // The 0.05 yalms allowed under the lead themselves.
    [Theory]
    [InlineData(9.96f, true)]
    [InlineData(9.94f, false)]
    [InlineData(10.06f, false)]
    public void GroundIsLevelOnlyRightUnderTheLead(float ground, bool met) =>
        Assert.Equal(met, LevelGround(Ready with { UnderLead = ground }));

    [Fact]
    public void WithNobodyToStandOnItNoGroundIsLevel() =>
        Assert.False(LevelGround(Ready with { LeadY = null, UnderLead = null, Places = [] }));
}
#endif
