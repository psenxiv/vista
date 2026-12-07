namespace Vista.Plugin.Choreography;

/// <summary>A facial expression as the game has it: its Emote row id, its name in the client's language, and its main timeline.</summary>
internal sealed record GameExpression(uint Id, string Name, ushort Timeline);
