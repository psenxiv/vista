namespace Vista.Core.Choreography;

/// <summary>Whether the selected actor's start can be brought to the camera.</summary>
public enum CameraStart
{
    /// <summary>It can't, whatever the mode.</summary>
    Never,

    /// <summary>Only the mode keeps it from being brought.</summary>
    OnlyInEdit,

    /// <summary>It can now.</summary>
    Now,
}
