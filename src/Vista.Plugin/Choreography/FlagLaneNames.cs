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
}
