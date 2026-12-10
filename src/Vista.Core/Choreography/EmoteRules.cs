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

    /// <summary>The end of the timeline key of an emote's version for when there's no target, which the game plays in its place then.</summary>
    private const string NoTarget = "_no_target";

    /// <summary>What the standing idle poses, which have no name of their own, are called, with their number after it.</summary>
    private const string IdlePoseName = "Idle Pose";

    /// <summary>What the idle poses with the weapon drawn are called, with their number after it.</summary>
    private const string WeaponIdlePoseName = "Weapon Idle Pose";

    /// <summary>An emote row as an offered emote, or null when it isn't offered.</summary>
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
        var weaponPose = pose.Groups[1].Success;
        var shown = pose.Success
            ? $"{(weaponPose ? WeaponIdlePoseName : IdlePoseName)} {int.Parse(pose.Groups[2].Value, CultureInfo.InvariantCulture)}"
            : name;
        if (shown.Length == 0)
            return null;
        if (IsExpression(key))
            return null;
        // An idle pose has no mode of its own, but the game loops it as it does any idle.
        var loops = pose.Success || loopsMode;
        if (!modeAllowed || (!loops && intro != 0))
            return null;
        // The game draws the weapon for a weapon idle pose as it plays, though its row doesn't say so.
        var weapon =
            drawsWeapon || weaponPose ? WeaponChange.Draws
            : key == SheatheKey ? WeaponChange.Sheathes
            : WeaponChange.None;
        return new GameEmote(id, shown, main, intro, loops, weapon);
    }

    /// <summary>True when <paramref name="key"/>, a main timeline's key, is a facial expression's.</summary>
    public static bool IsExpression(string key) => key.StartsWith(Facial, StringComparison.Ordinal);

    /// <summary><paramref name="emote"/>, whose main timeline's key is <paramref name="key"/>, as played with no target: the row and main timeline <paramref name="find"/> gives for its version for no target, when it has one.</summary>
    public static GameEmote WithoutTarget(GameEmote emote, string key, Func<string, (uint Row, ushort Main)?> find) =>
        find(key + NoTarget) is { } untargeted
            ? emote with
            {
                Plays = untargeted.Row,
                Main = untargeted.Main,
                AimedMain = emote.Main,
            }
            : emote;

    /// <summary>The timeline of a standing idle pose, or one with the weapon drawn (b_), with its number.</summary>
    [GeneratedRegex(@"^emote/(b_)?pose0*(\d+)_loop$")]
    private static partial Regex IdlePose();
}
