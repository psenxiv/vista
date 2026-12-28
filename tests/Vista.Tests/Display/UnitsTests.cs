using System.Globalization;
using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class UnitsTests
{
    [Fact]
    public void EachQuantityShowsTwoDecimalsAndItsUnit()
    {
        Assert.Equal("1.50 s", Units.Seconds(1.5));
        Assert.Equal("1.50", Units.SecondsValue(1.5));
        Assert.Equal("12.35 y", Units.Yalms(12.345f));
        Assert.Equal("0.25 y/s", Units.YalmsPerSecond(0.25f));
        // One decimal for an angle, none for a turn speed.
        Assert.Equal("-180.0°", Units.Degrees(-180f));
        Assert.Equal("1440°/s", Units.TurnSpeed(1440f));
        // Whole percent: 12.4 reads as 12%, 12.6 as 13%.
        Assert.Equal("12%", Units.Percent(12.4f));
        Assert.Equal("13%", Units.Percent(12.6f));
        // One decimal for a pace: 1.84 reads as 1.8 steps a second.
        Assert.Equal("1.8 steps/s", Units.StepsPerSecond(1.84f));
    }

    [Theory]
    // Three decimals above 0 and below 0.1, two otherwise: 0.0999 rounds to 0.100, and 0.1 itself reads 0.10.
    [InlineData(0f, "0.00 y/s", "%.2f")]
    [InlineData(0.001f, "0.001 y/s", "%.3f")]
    [InlineData(0.005f, "0.005 y/s", "%.3f")]
    [InlineData(0.0999f, "0.100 y/s", "%.3f")]
    [InlineData(0.1f, "0.10 y/s", "%.2f")]
    [InlineData(5f, "5.00 y/s", "%.2f")]
    public void ASlowSpeedShowsAThirdDecimal(float speed, string text, string field)
    {
        Assert.Equal(text, Units.YalmsPerSecond(speed));
        Assert.Equal(field, Units.YalmsPerSecondField(speed));
    }

    [Theory]
    // A percentage is a hundred times its fraction of 1: 0.25 is 25%, 1 is 100%.
    [InlineData(0f, 0f)]
    [InlineData(0.25f, 25f)]
    [InlineData(1f, 100f)]
    public void AFractionIsAHundredthOfItsPercentage(float fraction, float percent)
    {
        Assert.Equal(percent, Units.ToPercent(fraction), 1e-4f);
        Assert.Equal(fraction, Units.FromPercent(percent), 1e-6f);
    }

    [Theory]
    // Minutes, then seconds to two places, always: 192.9 s is 3 minutes and 12.90 s; 3600 s is 60 minutes.
    [InlineData(0.0, "0:00.00")]
    [InlineData(3.93, "0:03.93")]
    [InlineData(37.32, "0:37.32")]
    [InlineData(192.9, "3:12.90")]
    [InlineData(3600.0, "60:00.00")]
    // 59.999 s rounds to 60.00 s, which is 1:00.00, never 0:60.00.
    [InlineData(59.999, "1:00.00")]
    // Before the start reads as the start.
    [InlineData(-1.0, "0:00.00")]
    public void AClockReadsMinutesAndSeconds(double seconds, string clock)
    {
        Assert.Equal(clock, Units.Clock(seconds));
    }

    [Fact]
    public void HowFarThroughIsTheHeadsClockOverTheWholes()
    {
        Assert.Equal("0:03.93 / 3:12.90", Units.ClockOf(3.93, 192.9));
    }

    [Fact]
    public void ACommaDecimalCultureStillShowsAFullStop()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("1.50 s", Units.Seconds(1.5));
            Assert.Equal("1.50", Units.SecondsValue(1.5));
            Assert.Equal("0:01.50", Units.Clock(1.5));
            Assert.Equal("2.00 y", Units.Yalms(2f));
            Assert.Equal("3.00 y/s", Units.YalmsPerSecond(3f));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void TheFieldFormatsShareThoseDecimals()
    {
        Assert.Equal("%.2f s", Units.SecondsField);
        Assert.Equal("%.2f", Units.YalmsField);
        Assert.Equal("%.1f°", Units.DegreesField);
        Assert.Equal("%.0f°/s", Units.TurnSpeedField);
        Assert.Equal("%.0f%%", Units.PercentField);
        Assert.Equal("%.2f", Units.TurnsField);
    }

    // The tick labels pass the step's own format: 1 yalm at a 0.5 step's "0.0" reads "1.0 y", with a full stop.
    [Fact]
    public void YalmsTakeTheFormatTheyAreGiven() => Assert.Equal("1.0 y", Units.Yalms(1f, "0.0"));

    [Theory]
    // Two decimals: 0.304 reads 0.30 and 0.306 reads 0.31.
    [InlineData(0.3f, 0.304f, Units.YalmsUnitField, true)]
    [InlineData(0.3f, 0.306f, Units.YalmsUnitField, false)]
    // One decimal: 44.32 reads 44.3.
    [InlineData(44.3f, 44.32f, Units.DegreesField, true)]
    [InlineData(44.4f, 44.32f, Units.DegreesField, false)]
    // Whole numbers: 179.6 reads 180.
    [InlineData(180f, 179.6f, Units.TurnSpeedField, true)]
    [InlineData(179f, 179.6f, Units.TurnSpeedField, false)]
    public void ValuesReadTheSameToAFieldsDecimals(float a, float b, string format, bool same) =>
        Assert.Equal(same, Units.ReadSame(a, b, format));
}
