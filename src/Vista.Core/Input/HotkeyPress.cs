namespace Vista.Core.Input;

/// <summary>A press Vista takes: its hotkey, whether it acts now, whether it's hidden from the game, and whether the blocks panel owns it.</summary>
public readonly record struct HotkeyPress(HotkeyEntry Entry, bool Acts, bool Hidden, bool ForBlocks = false);
