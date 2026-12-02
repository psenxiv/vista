using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class WeaponTests
{
    private const uint Draw = 900;
    private const uint Sheathe = 901;

    private static WeaponChange ChangeOf(uint emote) =>
        emote switch
        {
            Draw => WeaponChange.Draws,
            Sheathe => WeaponChange.Sheathes,
            _ => WeaponChange.None,
        };

    private static bool? At(ActorSchedule schedule, double time) => Weapon.At(schedule, time, ChangeOf);

    [Theory]
    // Before the draw it's as it was; from the draw it's out, after its 3 s too; from the sheathe it's away.
    [InlineData(0.5, null)]
    [InlineData(1.0, true)]
    [InlineData(4.5, true)]
    [InlineData(5.0, false)]
    [InlineData(20.0, false)]
    public void TheWeaponIsAsTheLastEmoteToDrawOrSheatheItLeftIt(double time, bool? expected)
    {
        var schedule = Schedule([Emote(start: 1.0) with { Emote = Draw }, Emote(start: 5.0) with { Emote = Sheathe }]);
        Assert.Equal(expected, At(schedule, time));
    }

    [Fact]
    public void AnEmoteThatDoesNeitherLeavesItAsItWas()
    {
        var schedule = Schedule([Emote(start: 0.0) with { Emote = Draw }, Emote(start: 4.0)]);
        // Wave from 4 s changes nothing.
        Assert.Equal(true, At(schedule, 5.0));
        Assert.Null(At(Schedule([Emote(start: 0.0)]), 1.0));
    }

    [Fact]
    public void WithNoEmotesThatDrawItTheWeaponIsAsItWas() =>
        Assert.Null(At(Schedule([Walk(0f, 0f, 4f, start: 0.0)]), 10.0));

    [Fact]
    public void AnEmoteDrawsItOnceItHasTurned()
    {
        // The fixtures turn at 360° a second, so a quarter turn takes 0.25 s and the draw is at 1.25.
        var schedule = Schedule([Emote(MathF.PI / 2f, 1.0) with { Emote = Draw }]);
        Assert.Null(At(schedule, 1.2));
        Assert.Equal(true, At(schedule, 1.25));
    }
}
