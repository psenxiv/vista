#if DEBUG
using Vista.Core.Session;

namespace Vista.Core.SelfTest;

/// <summary>What a self-test run needs before it can start.</summary>
public static class SelfTestPrerequisites
{
    /// <summary>Every prerequisite, in the order their lights are shown.</summary>
    public static IReadOnlyList<SelfTestPrerequisite> Of(SelfTestReadings read) =>
        [
            new("GPose", read.InGpose, "Enter GPose"),
            new("Mode Off", read.Mode == CameraMode.Off, "Go to Off"),
            new("Lead set", read.LeadReady, "Pick a lead"),
            new("Partner set", read.PartnerReady, "Pick a partner"),
            new(
                "Level ground",
                SelfTestStageRules.Ground(read.LeadY, read.UnderLead, read.Places).Outcome == SelfTestOutcome.Pass,
                "Stand on level ground"
            ),
            new("Name unique", read.Namesakes == 0, "Another character has the lead's name"),
            new("Vista running", !read.Stopped, "Reload Vista"),
        ];

    /// <summary>True when every one of <paramref name="prerequisites"/> is met.</summary>
    public static bool AllMet(IReadOnlyList<SelfTestPrerequisite> prerequisites) =>
        prerequisites.All(prerequisite => prerequisite.Met);
}
#endif
