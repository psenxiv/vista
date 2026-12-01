#if DEBUG
namespace Vista.Plugin.Choreography;

/// <summary>The timeline's colours, as ImGui ABGR.</summary>
internal static class ActionColours
{
    public const uint Move = 0xFF759E1D;
    public const uint Emote = 0xFFDD777F;
    public const uint Playlist = 0xFF808788;

    /// <summary>What's written on a block.</summary>
    public const uint Text = 0xFF101010;

    /// <summary>What's written on a dimmed block, whose colour lets the dark window through.</summary>
    public const uint DimmedText = 0xFFE0E0E0;

    /// <summary>Where each run of an emote ends.</summary>
    public const uint Tick = 0x90101010;

    /// <summary>The selected block's outline.</summary>
    public const uint Outline = 0xFFFFFFFF;
}
#endif
