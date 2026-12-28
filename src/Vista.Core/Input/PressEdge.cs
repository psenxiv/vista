namespace Vista.Core.Input;

/// <summary>Tells a key's new presses from it being held.</summary>
public sealed class PressEdge
{
    private bool held;

    /// <summary>Reads the key each frame, true on a new press; one made while not <paramref name="listening"/> never counts, however long it's held.</summary>
    public bool Read(bool down, bool listening)
    {
        var pressed = down && !held && listening;
        held = down;
        return pressed;
    }
}
