#if DEBUG
using Dalamud.Game.ClientState.Objects.Enums;

namespace Vista.Plugin.Blocking;

/// <summary>What tells one of GPose's characters from another: its table index, name, a player's world, kind, game object id and base id.</summary>
internal sealed record GposeActor(int Index, string Name, string? World, ObjectKind Kind, ulong Id, uint BaseId);
#endif
