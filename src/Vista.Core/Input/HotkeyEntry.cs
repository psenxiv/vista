namespace Vista.Core.Input;

/// <summary>A hotkey Vista binds, named for the Plugin to look up and the Guide's {key:Name} tag to resolve, and what its command does with a held field edit.</summary>
public sealed record HotkeyEntry(string Name, Hotkey Hotkey, HeldEdit HeldEdit = HeldEdit.Kept);
