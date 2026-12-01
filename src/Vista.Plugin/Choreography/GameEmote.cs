#if DEBUG
namespace Vista.Plugin.Choreography;

/// <summary>An emote as the game has it: its id, its name in the client's language, main and intro timelines (0 for none), and whether the game loops it.</summary>
internal sealed record GameEmote(uint Id, string Name, ushort Main, ushort Intro, bool Loops);
#endif
