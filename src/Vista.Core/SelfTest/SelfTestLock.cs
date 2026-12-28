#if DEBUG
using Vista.Core.Session;

namespace Vista.Core.SelfTest;

/// <summary>What a self-test keeps the user from doing while it runs, and the settings it plays without.</summary>
public static class SelfTestLock
{
    /// <summary>True when an action must be refused: a self-test is <paramref name="running"/> and it isn't the one <paramref name="acting"/>.</summary>
    public static bool Blocks(bool running, bool acting) => running && !acting;

    /// <summary>What playing in Live hides: nothing while a self-test is <paramref name="running"/>, so its window and Stop stay up.</summary>
    public static LiveUi WhenLive(bool running, LiveUi chosen) => running ? LiveUi.ShowAll : chosen;

    /// <summary>The slates that run: no start slate while a self-test is <paramref name="running"/>, since it would hold the playlist.</summary>
    public static SlateSettings Slates(bool running, SlateSettings chosen) =>
        running ? chosen with { Start = false } : chosen;
}
#endif
