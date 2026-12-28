#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.SelfTest;

public class SelfTestAnimationsTests
{
    private const ushort WalkId = 13;
    private const ushort RunId = 22;

    /// <summary>Walks 2 y from 1 to 2 s, waves from 3 to 7 s, runs 4 y from 8 to 9 s, and sits on a chair from 10 s.</summary>
    private static readonly ActorSchedule Lead = Seated(
        Sitting(
            new Actor(
                Vector3.Zero,
                0f,
                [
                    Walk(0f, 0f, 2f, start: 1.0),
                    new EmoteAction(3.0, Wave, new EmoteLength.Seconds(4.0)),
                    Run(0f, 0f, 6f, start: 8.0),
                ]
            ),
            (10.0, OnChair)
        )
    );

    private static AskedAnimation? Asked(ActorSchedule schedule, double time) =>
        AskedAnimation.At(schedule, time, WalkId, RunId, SeatedEmotes, Seats);

    private static void Asks(string action, double began, ushort? main, AskedAnimation? asked, ushort opening = 0)
    {
        Assert.NotNull(asked);
        Assert.Equal(action, asked.Value.Action);
        Assert.Equal(began, asked.Value.Began, 1e-6);
        Assert.Equal((main, opening), (asked.Value.Main, asked.Value.Opening));
    }

    [Fact]
    public void EachActionAsksForItsOwnTimelines()
    {
        Asks("walk", 1.0, 13, Asked(Lead, 1.5));
        // Wave's main timeline is 100 and it has no opening.
        Asks("emote", 3.0, 100, Asked(Lead, 3.5));
        Asks("run", 8.0, 22, Asked(Lead, 8.5));
        // The chair's sit opens with 642 and goes on with 643.
        Asks("sit", 10.0, 643, Asked(Lead, 15.0), opening: 642);
    }

    [Fact]
    public void StandingAsksForNothing()
    {
        Assert.Null(Asked(Lead, 0.5));
        Assert.Null(Asked(Lead, 2.5));
        Assert.Null(Asked(Lead, 9.5));
    }

    [Fact]
    public void AnEmotePlayedOnceIsAskedForUntilTheGameEndsItAndAfreshEachRun()
    {
        // A run is 1.5 s; the game ends it 0.4 s early, and 0.1 s more is left: 1.0 s in, at 4.0 s.
        Asks("emote", 3.0, 100, Asked(Lead, 3.99));
        Assert.Null(Asked(Lead, 4.01));
        Assert.Null(Asked(Lead, 4.49));
        Asks("emote", 4.5, 100, Asked(Lead, 4.51));
    }

    [Fact]
    public void ALoopingEmoteIsAskedForAllAlong()
    {
        // Two seconds a run after half a second's opening; 2.4 s in is within the last 0.5 s of the first.
        var schedule = Seated(new Actor(Vector3.Zero, 0f, [new EmoteAction(0.0, Sit, new EmoteLength.Seconds(9.0))]));

        Asks("emote", 0.0, 643, Asked(schedule, 2.4), opening: 642);
    }

    [Fact]
    public void WhatTheGameDoesntHaveIsAskedForWithNoTimeline()
    {
        var unknown = Seated(new Actor(Vector3.Zero, 0f, [new EmoteAction(0.0, 9999, new EmoteLength.Seconds(3.0))]));

        Asks("emote", 0.0, null, Asked(unknown, 1.0));
        Asks("sit", 10.0, null, AskedAnimation.At(Lead, 11.0, WalkId, RunId, SeatedEmotes, NoSeats));
    }

    [Fact]
    public void ASitIsAskedForAsPlayedWithNoTarget()
    {
        // The chair's sit is 643 with no target; 644 is made up for one aimed at a target, which a seat never is.
        GameEmote? Emotes(uint id) => SeatedEmotes(id) is { } emote ? emote with { AimedMain = 644 } : null;

        Asks("sit", 10.0, 643, AskedAnimation.At(Lead, 15.0, WalkId, RunId, Emotes, Seats), opening: 642);
    }

    private static readonly AskedAnimation Walking = new("walk", 1.0, 13);

    /// <summary>Reads <paramref name="count"/> frames of the lead's walk playing <paramref name="playing"/>, the first at <paramref name="from"/> s and 0.1 s apart.</summary>
    private static void Read(SelfTestAnimations animations, double from, int count, ushort? playing)
    {
        for (var i = 0; i < count; i++)
            animations.Check("Lead", from + (i * 0.1), Walking, playing);
    }

    [Fact]
    public void AnotherAnimationInTheFirstTenFramesIsntCounted()
    {
        var animations = new SelfTestAnimations(("Lead", "walk"));
        Read(animations, 1.0, 10, 3);
        Read(animations, 2.0, 5, 13);

        Assert.Equal(SelfTestResult.Pass("animations", "5 frames; each shown by its frame 11"), animations.Result());
        Assert.Equal(
            "animations: first shown on frame 11 of 15 (Lead's walk from 1.00 s); 0 of 5 failed",
            animations.Facts
        );
    }

    [Fact]
    public void AnotherAnimationOnTheEleventhFrameFails()
    {
        var animations = new SelfTestAnimations(("Lead", "walk"));
        Read(animations, 1.0, 11, 3);

        Assert.Equal(
            SelfTestResult.Fail(
                "animations",
                "1 frame judged, 1 failed; first failure: Lead's walk at 2.00 s: animation 3, expected 13"
            ),
            animations.Result()
        );
        Assert.Equal(
            "animations: first shown on frame none of 11 (Lead's walk from 1.00 s); 1 of 1 failed",
            animations.Facts
        );
    }

    [Fact]
    public void EachPlayOfAnActionHasItsOwnFirstFrames()
    {
        var animations = new SelfTestAnimations(("Lead", "emote"));
        // The first run's animation shows from its fifth frame, the second's from its third.
        foreach (var (began, late) in new[] { (3.0, 4), (4.5, 2) })
            for (var i = 0; i < 11; i++)
                animations.Check(
                    "Lead",
                    began + (i * 0.1),
                    new AskedAnimation("emote", began, 100),
                    i < late ? (ushort)3 : (ushort)100
                );

        Assert.Equal(SelfTestResult.Pass("animations", "2 frames; each shown by its frame 5"), animations.Result());
        Assert.Equal(
            "animations: first shown on frame 5 of 11 (Lead's emote from 3.00 s), 3 of 11 (Lead's emote from 4.50 s); 0 of 2 failed",
            animations.Facts
        );
    }

    /// <summary>Twelve frames of the lead's sit, playing its opening until <paramref name="main"/>, counted from 1, and then its main timeline.</summary>
    private static SelfTestAnimations Sat(int main)
    {
        var animations = new SelfTestAnimations(("Lead", "sit"));
        var sit = new AskedAnimation("sit", 12.0, 643, Opening: 642);
        for (var i = 1; i <= 12; i++)
            animations.Check("Lead", 12.0 + i, sit, i < main ? (ushort)642 : (ushort)643);
        return animations;
    }

    [Fact]
    public void AnOpeningPassesHoweverLongItIsOnceTheMainTimelineShows()
    {
        var animations = Sat(main: 12);

        Assert.Equal(SelfTestResult.Pass("animations", "2 frames; each shown by its frame 1"), animations.Result());
        Assert.Equal(
            "animations: first shown on frame 1 of 12 (Lead's sit from 12.00 s, past its opening on frame 12); 0 of 2 failed",
            animations.Facts
        );
        // The main timeline seen only while the game changed over counts too.
        Assert.Equal(SelfTestOutcome.Pass, Sat(main: 1).Result().Outcome);
    }

    [Fact]
    public void AnOpeningThatNeverEndsFails()
    {
        var animations = Sat(main: 13);

        Assert.Equal(
            SelfTestResult.Fail("animations", "Lead's sit from 12.00 s never went on from its opening, animation 642"),
            animations.Result()
        );
        Assert.EndsWith("past its opening on frame none); 0 of 2 failed", animations.Facts, StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherAnimationThanAnOpeningOrItsMainTimelineFails()
    {
        var animations = new SelfTestAnimations(("Lead", "sit"));
        for (var i = 0; i < 11; i++)
            animations.Check("Lead", 12.0, new AskedAnimation("sit", 12.0, 643, Opening: 642), 3);

        Assert.EndsWith(
            "Lead's sit at 12.00 s: animation 3, expected 642 or 643",
            animations.Result().Detail,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void AMissingReadingAndAnUnknownAnimationFail()
    {
        var unread = new SelfTestAnimations(("Lead", "walk"));
        Read(unread, 1.0, 11, null);
        Assert.EndsWith("Lead's walk at 2.00 s: not read", unread.Result().Detail, StringComparison.Ordinal);

        var unknown = new SelfTestAnimations(("Lead", "emote"));
        for (var i = 0; i < 11; i++)
            unknown.Check("Lead", i, new AskedAnimation("emote", 0.0, null), 3);
        Assert.EndsWith(
            "Lead's emote at 10.00 s: animation 3, and the one asked for isn't known",
            unknown.Result().Detail,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void EveryActionExpectedMustBeJudged()
    {
        var animations = new SelfTestAnimations(("Lead", "walk"), ("Partner", "emote"));
        Read(animations, 1.0, 11, 13);

        Assert.Equal(SelfTestResult.Fail("animations", "no frames judged for Partner's emote"), animations.Result());
    }
}
#endif
