using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class AnimationMatchTests
{
    [Fact]
    public void TheEmotesOwnLengthIsPickedOverTheSeatsLoop()
    {
        // The sit's loop (emote/jmn, 3.233 s, as measured) loaded first and seated Cheer (2.5 s) second: Cheer, believed.
        Assert.Equal((1, true), AnimationMatch.Pick([3.233f, 2.5f], 2.5, waited: false));
    }

    [Fact]
    public void ALengthWithinTheToleranceMatches()
    {
        // 2.54 is 0.04 from 2.5, within 0.05; 2.56 is 0.06 away, outside it.
        Assert.Equal((0, true), AnimationMatch.Pick([2.54f], 2.5, waited: false));
        Assert.Null(AnimationMatch.Pick([2.56f], 2.5, waited: false));
    }

    [Fact]
    public void WithNoneAsLongItWaitsAndThenTakesTheFirstUnbelieved()
    {
        Assert.Null(AnimationMatch.Pick([3.233f, 1.0f], 2.5, waited: false));
        Assert.Equal((0, false), AnimationMatch.Pick([3.233f, 1.0f], 2.5, waited: true));
    }

    [Fact]
    public void WithNoNewAnimationThereIsNothingToPick()
    {
        Assert.Null(AnimationMatch.Pick([], 2.5, waited: true));
    }
}
