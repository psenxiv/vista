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

    /// <summary>The Walk effect's name.</summary>
    public const string Walk = "Walk";

    /// <summary>The name of Walk's pace.</summary>
    public const string Pace = "Pace";

    /// <summary>The effects that are set, as "Handheld 40%, Shake 20%, Walk 40% at 1.8 steps/s", or <see cref="Title"/> when none are.</summary>
    public static string Summary(CameraEffects effects)
    {
        string?[] parts =
        [
            effects.Handheld > 0f ? Amount(Handheld, effects.Handheld) : null,
            effects.Shake > 0f ? Amount(Shake, effects.Shake) : null,
            effects.Walk > 0f ? $"{Amount(Walk, effects.Walk)} at {Units.StepsPerSecond(effects.Pace)}" : null,
        ];
        return effects.Any ? string.Join(", ", parts.OfType<string>()) : Title;
    }

    private static string Amount(string name, float amount) => $"{name} {Units.Percent(Units.ToPercent(amount))}";
}
