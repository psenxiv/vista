using Vista.Core.Input;
using Xunit;

namespace Vista.Tests.Input;

public class PressEdgeTests
{
    [Fact]
    public void AHeldKeyIsOnePressUntilItsReleasedAndPressedAgain()
    {
        var edge = new PressEdge();

        // Up, down for two frames, up, down: a press is the first frame of each time down, so the second and the fifth.
        Assert.False(edge.Read(down: false, listening: true));
        Assert.True(edge.Read(down: true, listening: true));
        Assert.False(edge.Read(down: true, listening: true));
        Assert.False(edge.Read(down: false, listening: true));
        Assert.True(edge.Read(down: true, listening: true));
    }

    [Fact]
    public void AKeyStillDownAsTypingEndsIsNoPressUntilItsReleasedAndPressedAgain()
    {
        var edge = new PressEdge();

        // Pressed while typing: the text field's, not a press.
        Assert.False(edge.Read(down: true, listening: false));
        // Typing ends with the key still down, for two frames: it went down before, so it isn't new.
        Assert.False(edge.Read(down: true, listening: true));
        Assert.False(edge.Read(down: true, listening: true));
        // Released, then pressed with nothing typing: new.
        Assert.False(edge.Read(down: false, listening: true));
        Assert.True(edge.Read(down: true, listening: true));
    }

    [Fact]
    public void AKeyReleasedWhileTypingIsAPressTheNextTimeItGoesDown()
    {
        var edge = new PressEdge();

        // Down before typing, released during it, down after: the release was seen, so the last is new.
        Assert.True(edge.Read(down: true, listening: true));
        Assert.False(edge.Read(down: false, listening: false));
        Assert.True(edge.Read(down: true, listening: true));
    }
}
