namespace Vista.Core.Input;

/// <summary>Tells a key's new presses from it being held; one that goes down while nothing is listening isn't new until it's released and pressed again.</summary>
public sealed class PressEdge
{
    private bool held;

    /// <summary>Reads the key, true on a new press; call every frame, with <paramref name="listening"/> false while typing.</summary>
    public bool Read(bool down, bool listening)
    {
        var pressed = down && !held && listening;
        held = down;
        return pressed;
    }
}
