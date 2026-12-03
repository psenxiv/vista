namespace Vista.Core.Choreography;

/// <summary>An emote as the game has it: its id, its name in the client's language, main and intro timelines (0 for none), whether the game loops it, and what it does to the weapon.</summary>
public sealed record GameEmote(
    uint Id,
    string Name,
    ushort Main,
    ushort Intro,
    bool Loops,
    WeaponChange Weapon = WeaponChange.None
)
{
    /// <summary>The emote row the game is asked to play, which for an emote with a version for no target is that version's.</summary>
    public uint Plays { get; init; } = Id;
}
