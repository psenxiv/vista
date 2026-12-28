using Vista.Core.Session;

namespace Vista.Core.Choreography;

/// <summary>What the Timeline says over its rows while they can't be changed, and whether it still plays then.</summary>
public readonly record struct TimelineLock(string Text, bool Plays)
{
    public const string OutsideGpose = "Enter GPose to direct the actors";
    public const string Off = "Switch to View or Edit to use the Timeline";
    public const string Live = "Switch to View or Edit to change actions";

    /// <summary>Why the rows can't be changed in <paramref name="mode"/>, in GPose or not, or null when they can.</summary>
    public static TimelineLock? Of(CameraMode mode, bool gposing) =>
        !gposing ? new TimelineLock(OutsideGpose, Plays: false)
        : mode == CameraMode.Off ? new TimelineLock(Off, Plays: false)
        : mode == CameraMode.Live ? new TimelineLock(Live, Plays: true)
        : null;

    /// <summary>Whether a start can be brought to the camera in <paramref name="mode"/>, in GPose or not, while Vista is <paramref name="blocked"/> or not and an actor <paramref name="listed"/> on the Timeline is selected or not.</summary>
    public static CameraStart StartToCamera(CameraMode mode, bool gposing, bool blocked, bool listed) =>
        Of(CameraMode.Editing, gposing) is not null || blocked || !listed ? CameraStart.Never
        : mode == CameraMode.Editing ? CameraStart.Now
        : CameraStart.OnlyInEdit;
}
