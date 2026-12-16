using Vista.Core.Tracks.Aiming;

namespace Vista.Core.Display;

/// <summary>The aim modes as the editor names them.</summary>
public static class AimNames
{
    /// <summary>What <paramref name="aim"/> is called in the aim menu and the Shape window.</summary>
    public static string Name(AimMode aim) =>
        aim switch
        {
            AimMode.AimKeys => "Recorded aim",
            AimMode.PathTangent => "Direction of travel",
            AimMode.LookAt => "Look At",
            AimMode.WatchTarget => "Watch Target",
            _ => "Follow Target",
        };
}
