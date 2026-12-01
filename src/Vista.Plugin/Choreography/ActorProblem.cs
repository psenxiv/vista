#if DEBUG
namespace Vista.Plugin.Choreography;

/// <summary>Why an actor isn't written to, as it's shown.</summary>
internal static class ActorProblem
{
    public const string AnotherArea = "Made in another area";
    public const string NotInGpose = "Not in GPose";
    public const string PuttingBack = "Still being put back";
    public const string Fixed = "Can't be moved";
    public const string Busy = "Busy with something Vista can't interrupt";
    public const string NotLoaded = "Not loaded yet";
    public const string NoPosition = "Position can't be read";
}
#endif
