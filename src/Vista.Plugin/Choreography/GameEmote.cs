#if DEBUG
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>An emote as the game has it: its id, its name in the client's language, main and intro timelines (0 for none), whether the game loops it, and what it does to the weapon.</summary>
internal sealed record GameEmote(
    uint Id,
    string Name,
    ushort Main,
    ushort Intro,
    bool Loops,
    WeaponChange Weapon = WeaponChange.None
);
#endif
