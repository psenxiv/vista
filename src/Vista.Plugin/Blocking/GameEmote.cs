#if DEBUG
namespace Vista.Plugin.Blocking;

/// <summary>An emote as the game has it: its id, main and intro timelines (0 for none), and whether the game loops it.</summary>
internal sealed record GameEmote(uint Id, ushort Main, ushort Intro, bool Loops);
#endif
