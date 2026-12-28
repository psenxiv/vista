using Vista.Core.Scenes;
using Xunit;

namespace Vista.Tests.Scenes;

public class FailureNoticesTests
{
    private const string Full = "Could not save Dawn: The disk is full.";
    private const string Locked = "Could not save Dawn: The file is in use.";

    private readonly FailureNotices notices = new();

    [Fact]
    public void TheFirstFailureIsReported() => Assert.True(notices.Failed(Full));

    [Fact]
    public void TheSameFailureIsNotReportedAgain()
    {
        notices.Failed(Full);

        Assert.False(notices.Failed(Full));
        Assert.False(notices.Failed(Full));
    }

    [Fact]
    public void AnotherReasonIsReported()
    {
        notices.Failed(Full);

        Assert.True(notices.Failed(Locked));
        Assert.False(notices.Failed(Locked));
    }

    [Fact]
    public void TheSameFailureAfterASuccessIsReported()
    {
        notices.Failed(Full);
        notices.Cleared();

        Assert.True(notices.Failed(Full));
    }
}
