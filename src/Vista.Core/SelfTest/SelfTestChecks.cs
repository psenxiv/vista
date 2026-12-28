#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;

namespace Vista.Core.SelfTest;

/// <summary>The names the GPose checks' report lines give, and the scene the run plays: its name, its ids and where things in it are.</summary>
public static class SelfTestChecks
{
    /// <summary>The scene the run plays, replaced on every run.</summary>
    public const string SceneName = "Vista - Self Test";

    /// <summary>The file listing the camera regression cases.</summary>
    public const string RegressionCases = "Vista - Camera Regression Cases";

    /// <summary>How far above the scene's anchor the camera regression cases' own anchors are, in yalms: their lowest point is 10 below them.</summary>
    public const float RegressionHeight = 30f;

    /// <summary>The scene's row for the lead.</summary>
    public const int LeadRow = 1;

    /// <summary>The scene's row for the partner.</summary>
    public const int PartnerRow = 2;

    /// <summary>The scene's Watch Target shot's track.</summary>
    public static readonly Guid WatchTrack = new("5e1f7e57-0000-0000-0001-000000000000");

    /// <summary>The scene's Follow Target shot's track.</summary>
    public static readonly Guid FollowTrack = new("5e1f7e57-0000-0000-0001-000000000001");

    /// <summary>The scene's playlist of the camera regression cases.</summary>
    public static readonly Guid RegressionPlaylist = new("5e1f7e57-0000-0000-0003-000000000001");

    /// <summary>The scene's timeline with no rows, which follows the camera regression cases' playlist so no actor plays with them.</summary>
    public static readonly Guid RegressionTimeline = new("5e1f7e57-0000-0000-0004-000000000001");

    /// <summary>Where the lead starts, from the scene's anchor.</summary>
    public static readonly Vector3 LeadStart = Vector3.Zero;

    /// <summary>The marks the lead moves to in turn, from the scene's anchor.</summary>
    public static readonly IReadOnlyList<Vector3> LeadMarks = [new(4f, 0f, 3f), new(-2.3f, 0f, 3f)];

    /// <summary>Where the partner starts and stays, from the scene's anchor.</summary>
    public static readonly Vector3 PartnerStart = new(-3f, 0f, 0f);

    /// <summary>Both shots' anchor, from the scene's: the middle of the lead's path, so the lead is always nearer it than the partner.</summary>
    public static readonly Vector3 ShotAnchor = new(1f, 0f, 3f);

    /// <summary>The seat the lead sits down in.</summary>
    public static readonly ActorSitting LeadSeat = new(SeatKind.Chair, Height: 0.3f);

    /// <summary>The furthest the lead gets from the shots' anchor, in yalms: they move in straight lines, so it's at their start or a mark, with the ground there as far above or below as a run allows.</summary>
    public static readonly float LeadReach = LeadMarks
        .Prepend(LeadStart)
        .Max(place => Vector3.Distance(place, ShotAnchor + (Vector3.UnitY * SelfTestStageRules.GroundAtPlace)));

    /// <summary>Where the playhead is put by hand, in seconds: in the lead's run, back in their walk, then in their wave.</summary>
    public static readonly IReadOnlyList<double> ScrubTimes = [10.5, 2.25, 5.5];

    /// <summary>Where the timeline is played from as its window is closed, in seconds: past the lead's target flag, with time to spare before the end.</summary>
    public const double WindowTime = 13.0;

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
    public const string LiveWithTimeline = "live with the timeline";
    public const string WatchTarget = "watch target";
    public const string FollowTarget = "follow target";
}
#endif
