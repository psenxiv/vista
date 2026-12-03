using Vista.Core.Tracks.Effects;

namespace Vista.Core.Display;

/// <summary>A point's effects as the editor names and shows them, each amount as a percentage.</summary>
public static class EffectsText
{
    /// <summary>The effects menu's title, and the wand's tooltip while nothing is set.</summary>
    public const string Title = "Effects";

    /// <summary>The Handheld effect's name.</summary>
    public const string Handheld = "Handheld";

    /// <summary>The Shake effect's name.</summary>
    public const string Shake = "Shake";

    /// <summary>An amount of 0 to 1 as a percentage.</summary>
    public static float Percent(float amount) => amount * 100f;

    /// <summary>A percentage as an amount of 0 to 1.</summary>
    public static float FromPercent(float percent) => percent / 100f;

    /// <summary>The effects that are set, as "Handheld 40%, Shake 20%", or <see cref="Title"/> when none are.</summary>
    public static string Summary(CameraEffects effects) =>
        (effects.Handheld > 0f, effects.Shake > 0f) switch
        {
            (true, true) => $"{Amount(Handheld, effects.Handheld)}, {Amount(Shake, effects.Shake)}",
            (true, false) => Amount(Handheld, effects.Handheld),
            (false, true) => Amount(Shake, effects.Shake),
            _ => Title,
        };

    private static string Amount(string name, float amount) => $"{name} {Units.Percent(Percent(amount))}";
}
