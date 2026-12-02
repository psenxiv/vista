using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class PlayheadFollowTests
{
    private const float Length = 30f;
    private const float Frame = 0.1f;

    // 4 s wide, with its middle at 12 s.
    private static readonly TimingView View = new(10f, 14f);

    private readonly PlayheadFollow follow = new();

    [Fact]
    public void ThePlayheadGoesToTheMiddleByItself()
    {
        Play(11f);

        Assert.Equal(View, Next(View, 11.1f));
        Assert.Equal(View, Next(View, 11.2f));
    }

    [Fact]
    public void TheViewSlidesWithAPlayheadAtTheMiddle()
    {
        Play(12f);

        // Middles at 12.1 s and 12.2 s: 2 s less and more.
        var first = Next(View, 12.1f);
        IsFrom(10.1f, first);
        IsFrom(10.2f, Next(first, 12.2f));
    }

    [Fact]
    public void AViewAtTheEndStaysAndThePlayheadGoesOn()
    {
        // 26 to 30, with its middle at 28.
        Play(29f);

        IsFrom(26f, Next(new TimingView(26f, 30f), 29.1f));
    }

    [Fact]
    public void ASlideStopsAtTheEnd()
    {
        Play(27.95f);

        // The middle would be at 28.05 s, but 4 s wide within 30 s starts at 26 at the most.
        IsFrom(26f, Next(new TimingView(25.95f, 29.95f), 28.05f));
    }

    [Fact]
    public void APlayheadPastTheMiddleGlidesBackToIt()
    {
        Play(13f);

        // 1.12 s past the middle, 0.12 s of it this frame's: 1 s left, down to a factor e^(−0.12 / 0.12) = 0.367879 after one time constant.
        var view = follow.Next(View, 13.12f, playing: true, dt: 0.12f, Length);

        // The middle is 0.367879 s behind 13.12 s: 12.752121, 2 s more than the start.
        IsFrom(10.752121f, view);
    }

    [Fact]
    public void ABlockedFrameGlidesRatherThanJumps()
    {
        Play(12f);

        // A second has passed but the frame took 0.12 s: 1 − 0.12 = 0.88 s left, to 0.88 × 0.367879 = 0.323734 s. 13 − 0.323734 − 2.
        IsFrom(10.676266f, follow.Next(View, 13f, playing: true, dt: 0.12f, Length));
    }

    [Theory]
    [InlineData(20f, 18f)] // After the view.
    [InlineData(5f, 3f)] // Before it.
    public void APlayheadOutOfViewIsPutAtTheMiddleAtOnce(float time, float from) => IsFrom(from, Play(time));

    [Theory]
    [InlineData(1f, 0f)] // 2 s before 1 s is before the start.
    [InlineData(29f, 26f)] // 2 s after 29 s is past the end.
    public void APlayheadOutOfViewNearAnEndStopsThere(float time, float from) => IsFrom(from, Play(time));

    [Fact]
    public void ThePlayheadAtEitherEdgeIsInView()
    {
        // Pressing play moves nothing on, so the first frame glides for its whole 0.12 s: 2 × 0.367879 = 0.735759 s left of 2 s.
        IsFrom(11.264241f, follow.Next(View, 14f, playing: true, dt: 0.12f, Length));
        Assert.Equal(View, new PlayheadFollow().Next(View, 10f, playing: true, Frame, Length));
    }

    [Fact]
    public void NothingMovesWhilePaused() => Assert.Equal(View, follow.Next(View, 20f, playing: false, Frame, Length));

    [Fact]
    public void AWholeViewStays()
    {
        Play(20f);

        Assert.Equal(TimingView.Whole(Length), Next(TimingView.Whole(Length), 20.1f));
    }

    [Fact]
    public void AViewSlidByHandStaysEvenWithThePlayheadOutOfIt()
    {
        Play(12f);

        follow.Hold();

        Assert.Equal(View, Next(View, 12.1f));
        Assert.Equal(View, Next(View, 20f));
    }

    [Fact]
    public void PlayingAgainFollowsAgain()
    {
        Play(12f);
        follow.Hold();

        follow.Next(View, 12f, playing: false, Frame, Length);

        // Out of view, so straight to the middle: 20 − 2.
        IsFrom(18f, Next(View, 20f));
    }

    [Fact]
    public void AViewSlidByHandBeforePlayingIsFollowed()
    {
        follow.Next(View, 12f, playing: false, Frame, Length);
        follow.Hold();

        IsFrom(18f, Next(View, 20f));
    }

    [Fact]
    public void GoingBackFollowsAgain()
    {
        Play(12f);
        follow.Hold();
        Next(View, 12.1f);

        // Back at the start, out of view: from 0.
        IsFrom(0f, Next(View, 0f));
    }

    private TimingView Play(float time) => Next(View, time);

    private TimingView Next(TimingView view, float time) => follow.Next(view, time, playing: true, Frame, Length);

    private static void IsFrom(float from, TimingView view)
    {
        Assert.Equal(from, view.From, 1e-4f);
        Assert.Equal(from + 4f, view.To, 1e-4f);
    }

    [Fact]
    public void APlayheadThatMovesLessThanTheFrameGlidesFromWhereItGot()
    {
        Play(13f);

        // 1.05 s past the middle, 0.05 s of it this frame's: 1 × 0.367879 left, so the middle is at 13.05 − 0.367879 = 12.682121.
        IsFrom(10.682121f, follow.Next(View, 13.05f, playing: true, dt: 0.12f, Length));
    }

    [Fact]
    public void AViewSlidByHandStaysThroughAFrameThePlayheadDoesntMove()
    {
        Play(12f);
        follow.Hold();

        Next(View, 12f);

        Assert.Equal(View, Next(View, 12.5f));
    }
}
