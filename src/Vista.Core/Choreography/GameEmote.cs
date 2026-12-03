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

    /// <summary>The main timeline of the version aimed at a target, whose row is <see cref="Id"/>.</summary>
    public ushort AimedMain { get; init; } = Main;

    /// <summary>The row and main timeline of the version aimed at a target, or of the version for no target.</summary>
    public (uint Row, ushort Main) Version(bool aimed) => aimed ? (Id, AimedMain) : (Plays, Main);
}
