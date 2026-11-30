using FFXIVClientStructs.FFXIV.Client.UI;
using Vista.Core.Session;

namespace Vista.Plugin.Game;

/// <summary>The game chimes the slate plays.</summary>
internal static class Chimes
{
    // Chat sound effects, as numbered in <se.1> to <se.16>.
    private const uint Tick = 12;
    private const uint Flash = 4;

    /// <summary>Plays <paramref name="cue"/>'s chime; call on the game's thread.</summary>
    public static void Play(SlateCue cue) => UIGlobals.PlayChatSoundEffect(cue == SlateCue.Tick ? Tick : Flash);
}
