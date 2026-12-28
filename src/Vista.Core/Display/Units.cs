using System.Globalization;
using static System.FormattableString;

namespace Vista.Core.Display;

/// <summary>How the editor shows seconds, yalms, speeds, degrees, percentages, paces and turns: one precision each, always with a full stop.</summary>
public static class Units
{
    /// <summary>ImGui's format for seconds under a heading that names the unit: two decimals, fine enough for keys 0.05 s apart.</summary>
    public const string SecondsNumber = "%.2f";

    /// <summary>ImGui's format for seconds with their unit.</summary>
    public const string SecondsField = SecondsNumber + " s";

    /// <summary>ImGui's format for a position, height or distance in yalms: two decimals.</summary>
    public const string YalmsField = "%.2f";

    /// <summary>ImGui's format for yalms with their unit.</summary>
    public const string YalmsUnitField = YalmsField + " y";

    /// <summary>ImGui's format for a count of turns: two decimals.</summary>
    public const string TurnsField = "%.2f";

    // Speeds above 0 and below this, in yalms per second, show a third decimal.
    private const float SlowSpeed = 0.1f;

    /// <summary>ImGui's format for an angle in degrees: one decimal.</summary>
    public const string DegreesField = "%.1f°";

    /// <summary>ImGui's format for a turn speed in degrees per second: whole degrees.</summary>
    public const string TurnSpeedField = "%.0f°/s";

    /// <summary>ImGui's format for a percentage: whole percent.</summary>
    public const string PercentField = "%.0f%%";

    /// <summary>ImGui's format for a pace in steps a second: one decimal.</summary>
    public const string StepsPerSecondField = "%.1f steps/s";

    /// <summary>What goes on for ever, until it's stopped.</summary>
    public const string Endless = "∞";

    /// <summary><paramref name="seconds"/> as text with its unit, to <see cref="SecondsField"/>'s precision.</summary>
    public static string Seconds(double seconds) => $"{SecondsValue(seconds)} s";

    /// <summary><paramref name="seconds"/> as text without its unit, to <see cref="SecondsNumber"/>'s precision.</summary>
    public static string SecondsValue(double seconds) => Invariant($"{seconds:0.00}");

    /// <summary><paramref name="seconds"/> as minutes and seconds to two places, "3:12.90"; before the start reads as "0:00.00".</summary>
    public static string Clock(double seconds)
    {
        // Rounded to hundredths first, so 59.999 s is 1:00.00, never 0:60.00.
        var hundredths = (long)Math.Round(Math.Max(seconds, 0.0) * 100.0);
        return Invariant($"{hundredths / 6000}:{hundredths % 6000 / 100:00}.{hundredths % 100:00}");
    }

    /// <summary>How far through <paramref name="total"/> seconds <paramref name="seconds"/> is, as "0:03.93 / 3:12.90".</summary>
    public static string ClockOf(double seconds, double total) => $"{Clock(seconds)} / {Clock(total)}";

    /// <summary><paramref name="yalms"/> as text with its unit, to <see cref="YalmsField"/>'s precision.</summary>
    public static string Yalms(float yalms) => Yalms(yalms, "0.00");

    /// <summary><paramref name="yalms"/> as text with its unit, in the .NET number <paramref name="format"/>.</summary>
    public static string Yalms(float yalms, string format) =>
        $"{yalms.ToString(format, CultureInfo.InvariantCulture)} y";

    /// <summary>ImGui's format for a field showing <paramref name="speed"/> in yalms per second: two decimals, or three above 0 and below 0.1.</summary>
    public static string YalmsPerSecondField(float speed) => IsSlow(speed) ? "%.3f" : "%.2f";

    /// <summary><paramref name="speed"/> in yalms per second as text with its unit, to <see cref="YalmsPerSecondField"/>'s precision.</summary>
    public static string YalmsPerSecond(float speed) =>
        IsSlow(speed) ? Invariant($"{speed:0.000} y/s") : Invariant($"{speed:0.00} y/s");

    /// <summary><paramref name="degrees"/> as text with its unit, to <see cref="DegreesField"/>'s precision.</summary>
    public static string Degrees(float degrees) => Invariant($"{degrees:0.0}°");

    /// <summary><paramref name="percent"/> as text with a percent sign, to <see cref="PercentField"/>'s precision.</summary>
    public static string Percent(float percent) => Invariant($"{percent:0}%");

    /// <summary><paramref name="pace"/> in steps a second as text with its unit, to <see cref="StepsPerSecondField"/>'s precision.</summary>
    public static string StepsPerSecond(float pace) => Invariant($"{pace:0.0} steps/s");

    /// <summary>A fraction of 1 as a percentage.</summary>
    public static float ToPercent(float fraction) => fraction * 100f;

    /// <summary>A percentage as a fraction of 1.</summary>
    public static float FromPercent(float percent) => percent / 100f;

    /// <summary><paramref name="degreesPerSecond"/> as text with its unit, to <see cref="TurnSpeedField"/>'s precision.</summary>
    public static string TurnSpeed(float degreesPerSecond) => Invariant($"{degreesPerSecond:0}°/s");

    /// <summary>True when a field with ImGui number <paramref name="format"/>, which gives its decimals, shows both values as the same text.</summary>
    public static bool ReadSame(float a, float b, string format)
    {
        var scale = Math.Pow(10.0, format[format.IndexOf('.') + 1] - '0');
        return Math.Round(a * scale).Equals(Math.Round(b * scale));
    }

    private static bool IsSlow(float speed) => speed is > 0f and < SlowSpeed;
}
