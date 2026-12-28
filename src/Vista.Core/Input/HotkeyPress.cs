namespace Vista.Core.Input;

/// <summary>A press Vista takes: its hotkey, whether it acts now, whether it's hidden from the game, and whether the timeline owns it.</summary>
public readonly record struct HotkeyPress(HotkeyEntry Entry, bool Acts, bool Hidden, bool ForTimeline = false)
{
    /// <summary>What the press does with a held field edit: its hotkey's answer, but the timeline's Delete leaves the edit alone.</summary>
    public HeldEdit HeldEdit => ForTimeline && Entry.HeldEdit == HeldEdit.Dropped ? HeldEdit.Kept : Entry.HeldEdit;
}
