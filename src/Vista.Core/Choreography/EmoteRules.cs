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

    /// <summary>What the chair's poses, which have no name of their own and aren't offered, are called, with their number after it.</summary>
    private const string ChairPoseName = "Chair Pose";

    /// <summary>What the ground's poses are called, with their number after it.</summary>
    private const string GroundPoseName = "Ground Pose";

    /// <summary>The emote mode of sitting on the ground, as the game's EmoteMode sheet numbers it.</summary>
    private const uint GroundMode = 1;

    /// <summary>The emote mode of sitting in a chair.</summary>
    private const uint ChairMode = 2;

    /// <summary>An emote row in emote mode <paramref name="mode"/> as an emote, offered unless it's a seat's own, or null when it's unknown.</summary>
    public static GameEmote? Read(
        uint id,
        string name,
        string key,
        ushort main,
        ushort intro,
        uint mode,
        bool modeAllowed,
        bool loopsMode,
        bool drawsWeapon
    )
    {
        var pose = IdlePose().Match(key);
        var weaponPose = pose.Groups[1].Success;
        var seatPose = SeatPose(key);
        var shown =
            pose.Success
                ? $"{(weaponPose ? WeaponIdlePoseName : IdlePoseName)} {int.Parse(pose.Groups[2].Value, CultureInfo.InvariantCulture)}"
            : seatPose is { } seated
                ? $"{(seated.Kind == SeatKind.Chair ? ChairPoseName : GroundPoseName)} {seated.Number}"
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
        return new GameEmote(id, shown, main, intro, loops, weapon)
        {
            Offered = seatPose is null && mode is not (GroundMode or ChairMode),
        };
    }

    /// <summary>True when <paramref name="key"/>, a main timeline's key, is a facial expression's.</summary>
    public static bool IsExpression(string key) => key.StartsWith(Facial, StringComparison.Ordinal);

    /// <summary><paramref name="emote"/>, whose main timeline's key is <paramref name="key"/>, as played with no target: the row and the main, chair and ground timelines <paramref name="find"/> gives for its version for no target, when it has one.</summary>
    public static GameEmote WithoutTarget(
        GameEmote emote,
        string key,
        Func<string, (uint Row, ushort Main, ushort ChairMain, ushort GroundMain)?> find
    ) =>
        find(key + NoTarget) is { } untargeted
            ? emote with
            {
                Plays = untargeted.Row,
                Main = untargeted.Main,
                AimedMain = emote.Main,
                ChairMain = untargeted.ChairMain,
                GroundMain = untargeted.GroundMain,
                AimedChairMain = emote.ChairMain,
                AimedGroundMain = emote.GroundMain,
            }
            : emote;

    /// <summary>The emote mode of sitting on <paramref name="kind"/>, as the game's EmoteMode sheet numbers it.</summary>
    public static uint ModeOf(SeatKind kind) => kind == SeatKind.Chair ? ChairMode : GroundMode;

    /// <summary>The kind of seat and number of a seated pose's main timeline <paramref name="key"/>, or null for any other.</summary>
    public static (SeatKind Kind, int Number)? SeatPose(string key) =>
        SeatedPose().Match(key) is { Success: true } pose
            ? (
                pose.Groups[1].Value == "s" ? SeatKind.Chair : SeatKind.Ground,
                int.Parse(pose.Groups[2].Value, CultureInfo.InvariantCulture)
            )
            : null;

    /// <summary>The timeline of a standing idle pose, or one with the weapon drawn (b_), with its number.</summary>
    [GeneratedRegex(@"^emote/(b_)?pose0*(\d+)_loop$")]
    private static partial Regex IdlePose();

    /// <summary>The timeline of a pose seated in a chair (s_) or on the ground (j_), with its number.</summary>
    [GeneratedRegex(@"^emote/(s|j)_pose0*(\d+)_loop$")]
    private static partial Regex SeatedPose();
}
