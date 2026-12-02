using System.Globalization;
using System.Text.RegularExpressions;

namespace Vista.Core.Choreography;

/// <summary>Which of the game's emotes are offered, and what each is called and does.</summary>
public static partial class EmoteRules
{
    /// <summary>The start of the timeline keys of facial expressions, which play over whatever the body is doing.</summary>
    private const string Facial = "facial/";

    /// <summary>The timeline of the emote that puts the weapon away, which the game's emote data doesn't otherwise mark.</summary>
    private const string SheatheKey = "event/event_bt_deactive";

    /// <summary>What the standing idle poses, which have no name of their own, are called, with their number after it.</summary>
    private const string IdlePoseName = "Idle Pose";

    /// <summary>An emote row with main timeline <paramref name="key"/> as an emote, with what it does to the weapon, a standing idle pose named for its number, or null for one with no name or only a face's timeline, one whose mode isn't <paramref name="modeAllowed"/>, or one played once after an opening, which can't be run again as a whole. <paramref name="loopsMode"/> is a mode the game loops the emote in.</summary>
    public static GameEmote? Read(
        uint id,
        string name,
        string key,
        ushort main,
        ushort intro,
        bool modeAllowed,
        bool loopsMode,
        bool drawsWeapon
    )
    {
        var pose = IdlePose().Match(key);
        var shown = pose.Success
            ? $"{IdlePoseName} {int.Parse(pose.Groups[1].Value, CultureInfo.InvariantCulture)}"
            : name;
        if (shown.Length == 0)
            return null;
        if (key.StartsWith(Facial, StringComparison.Ordinal))
            return null;
        // An idle pose has no mode of its own, but the game loops it as it does any idle.
        var loops = pose.Success || loopsMode;
        if (!modeAllowed || (!loops && intro != 0))
            return null;
        var weapon =
            drawsWeapon ? WeaponChange.Draws
            : key == SheatheKey ? WeaponChange.Sheathes
            : WeaponChange.None;
        return new GameEmote(id, shown, main, intro, loops, weapon);
    }

    /// <summary>The timeline of a standing idle pose, with its number.</summary>
    [GeneratedRegex(@"^emote/pose0*(\d+)_loop$")]
    private static partial Regex IdlePose();
}
