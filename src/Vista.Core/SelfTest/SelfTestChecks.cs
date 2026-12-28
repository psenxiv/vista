#if DEBUG
namespace Vista.Core.SelfTest;

/// <summary>The checks run in GPose, by the names their report lines give, and when they can run.</summary>
public static class SelfTestChecks
{
    /// <summary>The scene the GPose checks play, replaced on every run.</summary>
    public const string SceneName = "Vista - Self Test";

    /// <summary>The scene's row for the lead.</summary>
    public const int LeadRow = 1;

    /// <summary>The scene's row for the partner.</summary>
    public const int PartnerRow = 2;

    /// <summary>How far from the scene's anchor anything in it is, in yalms.</summary>
    public const float LayoutReach = 6f;

    /// <summary>The scene's Watch Target shot's track.</summary>
    public static readonly Guid WatchTrack = new("5e1f7e57-0000-0000-0001-000000000000");

    /// <summary>The scene's Follow Target shot's track.</summary>
    public static readonly Guid FollowTrack = new("5e1f7e57-0000-0000-0001-000000000001");

    public const string Ground = "ground";
    public const string Placing = "placing";
    public const string ModelPutBack = "model put back";
    public const string ModelSeen = "model seen";
    public const string LettingGo = "letting go";
    public const string Playback = "playback";
    public const string Animations = "animations";
    public const string Sitting = "sitting";
    public const string TargetAndExpression = "target and expression";
    public const string Scrubbing = "scrubbing";
    public const string WindowClosed = "window closed";
    public const string LiveWithTheTimeline = "live with the timeline";
    public const string WatchTarget = "watch target";
    public const string FollowTarget = "follow target";

    /// <summary>Every GPose check's name, in the order they run.</summary>
    public static IReadOnlyList<string> InGpose { get; } =
    [
        Ground,
        Placing,
        ModelPutBack,
        ModelSeen,
        LettingGo,
        Playback,
        Animations,
        Sitting,
        TargetAndExpression,
        Scrubbing,
        WindowClosed,
        LiveWithTheTimeline,
        WatchTarget,
        FollowTarget,
    ];

    /// <summary>Every GPose check as skipped, for a run outside GPose.</summary>
    public static IReadOnlyList<SelfTestResult> SkippedOutsideGpose { get; } =
    [.. InGpose.Select(check => SelfTestResult.Skip(check, "not in GPose"))];

    /// <summary>Why the GPose checks can't run now, or null when they can; <paramref name="loadRefusal"/> is why the session can't load a scene, or null.</summary>
    public static string? Refusal(
        bool running,
        bool loggedIn,
        bool stopped,
        bool betweenAreas,
        bool inGpose,
        bool leadPresent,
        bool leadDrawn,
        bool partnerPresent,
        bool partnerDrawn,
        string? loadRefusal
    ) =>
        running ? SelfTestRules.Running
        : !loggedIn ? SelfTestRules.LoggedOut
        : stopped ? SelfTestRules.Stopped
        : betweenAreas ? SelfTestRules.BetweenAreas
        : !inGpose ? "Self-test: go into GPose first."
        : !leadPresent ? "Self-test: the lead isn't in GPose."
        : !leadDrawn ? "Self-test: the lead isn't drawn."
        : !partnerPresent ? "Self-test: choose a partner who's in GPose."
        : !partnerDrawn ? "Self-test: the partner isn't drawn."
        : loadRefusal;
}
#endif
