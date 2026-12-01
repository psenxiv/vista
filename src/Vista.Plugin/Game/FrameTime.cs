using FFXIVClientStructs.FFXIV.Client.System.Framework;

namespace Vista.Plugin.Game;

/// <summary>The game's own frame time.</summary>
internal static unsafe class FrameTime
{
    /// <summary>How long this frame is in seconds, as the game animates characters by; 0 with no framework. Dalamud's UpdateDelta is cut to whole milliseconds, so it runs slow.</summary>
    public static float Seconds
    {
        get
        {
            var framework = Framework.Instance();
            return framework == null ? 0f : framework->FrameDeltaTime;
        }
    }
}
