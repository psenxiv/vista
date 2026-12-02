namespace Vista.Core.Input;

/// <summary>A hotkey Vista binds, named for the Plugin to look up and the Guide's {key:Name} tag to resolve.</summary>
public sealed record HotkeyEntry(string Name, Hotkey Hotkey)
{
    /// <summary>False for a key of the Timeline, which is in debug builds only and has no Guide page yet.</summary>
    public bool InGuide { get; init; } = true;
}
