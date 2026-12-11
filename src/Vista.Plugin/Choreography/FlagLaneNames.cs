using Dalamud.Interface;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>What each row of flags under an actor's actions is called.</summary>
internal static class FlagLaneNames
{
    /// <summary>The name of <paramref name="lane"/>'s row, as its label shows it.</summary>
    public static string Of(FlagLane lane) =>
        lane switch
        {
            FlagLane.Target => "Target",
            FlagLane.Expression => "Expression",
            FlagLane.Sitting => "Sitting",
            _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, "There's no such row of flags."),
        };

    /// <summary>The icon beside <paramref name="lane"/>'s name in the Inspector and the Timeline's rows.</summary>
    public static FontAwesomeIcon IconOf(FlagLane lane) =>
        lane switch
        {
            FlagLane.Target => FontAwesomeIcon.Crosshairs,
            FlagLane.Expression => FontAwesomeIcon.Smile,
            FlagLane.Sitting => FontAwesomeIcon.Chair,
            _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, "There's no such row of flags."),
        };

    /// <summary>What <paramref name="lane"/>'s flags are called together, as the fold's tooltip lists them.</summary>
    public static string Together(FlagLane lane) =>
        lane == FlagLane.Sitting ? "sitting" : Of(lane).ToLowerInvariant() + "s";
}
