using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

// Wave's runs are 1.5 s with no opening; Sit opens with 0.5 s and then runs 2 s.
public class EmoteSkipTests
{
    private const double Seconds = 0.001;

    [Fact]
    public void ASkipCutsTheStartOffTheFirstRun()
    {
        var schedule = Schedule([Waves(1, start: 0.0) with { Skip = 0.5 }]);

        // 1.5 − 0.5 = 1 s, and 0.2 s in it's 0.7 s into the animation.
        BlockIs(schedule, 0, 0.0, 1.0);
        Assert.Equal(0.7, schedule.At(0.2).Into, Seconds);
    }

    [Fact]
    public void RunsAfterTheFirstAreWhole()
    {
        var schedule = Schedule([Waves(2, start: 0.0) with { Skip = 0.5 }]);

        // 1 s of the first run and 1.5 s of the second; the first ends at 1.
        BlockIs(schedule, 0, 0.0, 2.5);
        Assert.Equal(1.0, schedule.RunEnd(0, 0.0), Seconds);
        Assert.Equal(2.5, schedule.RunEnd(0, 1.2), Seconds);
    }

    [Fact]
    public void ASkipCanCutIntoTheOpening()
    {
        var schedule = Schedule([new EmoteAction(0.0, Sit, new EmoteLength.Times(1)) { Skip = 0.3 }]);

        // 0.5 + 2 − 0.3 = 2.2 s, with 0.2 s of the opening left.
        BlockIs(schedule, 0, 0.0, 2.2);
        Assert.Equal(0.2, schedule.RunOf(0).Opening, Seconds);
    }

    [Fact]
    public void AnEmoteGivenSecondsLastsThemWhateverItSkips()
    {
        var schedule = Schedule([Emote(start: 0.0) with { Skip = 0.5 }]);

        // 3 s long; 1 s in it's 1.5 s into the animation.
        BlockIs(schedule, 0, 0.0, 3.0);
        Assert.Equal(1.5, schedule.At(1.0).Into, Seconds);
    }

    [Theory]
    // None, as asked, and at most all but 0.1 s of the 1.5 s first run.
    [InlineData(-1.0, 0.0)]
    [InlineData(0.4, 0.4)]
    [InlineData(10.0, 1.4)]
    public void ASkipIsHeldWithinTheFirstRun(double asked, double expected)
    {
        var schedule = Schedule([Waves(1, start: 0.0)]);
        var skipped = (EmoteAction)ActionEditing.SetSkip(schedule, 0, asked).Actions[0];
        Assert.Equal(expected, skipped.Skip, Seconds);
    }

    [Fact]
    public void AnOpenEmoteAloneSkipsWithinItsFirstRun()
    {
        // Wave's first run is 1.5 s, so 0.5 s is within the 1.4 s it can skip, with no next action to make room for.
        var schedule = Schedule([Open(start: 0.0)]);
        var skipped = (EmoteAction)ActionEditing.SetSkip(schedule, 0, 0.5).Actions[0];
        Assert.Equal(0.5, skipped.Skip, Seconds);
    }

    [Fact]
    public void AMoveCanSkipNothing()
    {
        var schedule = Schedule([Walk(0f, 0f, 4f, start: 0.0)]);
        Assert.Same(schedule.Actor, ActionEditing.SetSkip(schedule, 0, 1.0));
    }

    [Fact]
    public void ResizingToWholeRunsCountsTheSkip()
    {
        var schedule = Schedule([Waves(1, start: 0.0) with { Skip = 0.5 }]);

        // Runs end at 1 and 2.5, so 2.4 is nearest the second.
        var resized = (EmoteAction)ActionEditing.Resize(schedule, 0, 2.4, whole: true).Actions[0];
        Assert.Equal(new EmoteLength.Times(2), resized.Length);
    }

    [Fact]
    public void LesseningAnOpenEmotesSkipPushesTheNextPastItsFirstRun()
    {
        // Waves skipping 1 s runs from 0 to 0.5, and the next starts there. With no skip its first run ends at 1.5.
        var schedule = Schedule([Open(start: 0.0) with { Skip = 1.0 }, Emote(start: 0.5)]);

        StartsAre(ActionEditing.SetSkip(schedule, 0, 0.0), 0.0, 1.5);
    }

    [Fact]
    public void ASkipThatIsNotANumberIsNone() =>
        Assert.Equal(0.0, Schedule([Open() with { Skip = double.NaN }]).SkipOf(0), 1e-9);

    [Fact]
    public void AnEmotesOpeningIsItsWholeOpeningWhateverItSkips()
    {
        // Sit opens with 0.5 s; skipping 0.3 s leaves 0.2 s of it to play, but the opening is still 0.5 s.
        var schedule = Schedule([new EmoteAction(0.0, Sit, new EmoteLength.Open()) with { Skip = 0.3 }]);

        Assert.Equal(0.5, schedule.FullRunOf(0).Opening, 1e-9);
        Assert.Equal(0.2, schedule.RunOf(0).Opening, 1e-9);
    }
}
