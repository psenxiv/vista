using Vista.Core.Input;
using Xunit;

namespace Vista.Tests.Input;

public class PromptEscapeTests
{
    [Fact]
    public void WithNoFieldFocusedTheKeyGoingDownCancelsOnce()
    {
        var escape = new PromptEscape();

        // Up, then down for two frames: only the frame it goes down on is a press.
        Assert.False(escape.Read(down: false, opening: true, typing: false, typed: false));
        Assert.True(escape.Read(down: true, opening: false, typing: false, typed: false));
        Assert.False(escape.Read(down: true, opening: false, typing: false, typed: false));
    }

    [Fact]
    public void AnEscapeAlreadyDownAsThePromptOpensIsIgnored()
    {
        var escape = new PromptEscape();

        Assert.False(escape.Read(down: true, opening: true, typing: false, typed: false));
        Assert.False(escape.Read(down: true, opening: false, typing: false, typed: false));
    }

    [Fact]
    public void AnEscapeTheInputMethodTakesNeverCancels()
    {
        var escape = new PromptEscape();

        // The key goes down but the field never gets it, and it's still down for a frame after the field lets go.
        Assert.False(escape.Read(down: false, opening: true, typing: false, typed: false));
        Assert.False(escape.Read(down: true, opening: false, typing: true, typed: false));
        Assert.False(escape.Read(down: true, opening: false, typing: false, typed: false));
    }

    [Fact]
    public void AnEscapeTheFocusedFieldGetsCancels()
    {
        var escape = new PromptEscape();

        Assert.False(escape.Read(down: false, opening: true, typing: false, typed: false));
        // The field's own press counts even while the physical key reads up, as with the game's window inactive.
        Assert.True(escape.Read(down: false, opening: false, typing: true, typed: true));
    }
}
