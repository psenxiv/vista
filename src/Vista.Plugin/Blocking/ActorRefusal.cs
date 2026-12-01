#if DEBUG
namespace Vista.Plugin.Blocking;

/// <summary>Why nothing may be written to an actor, and whether it's gone for good rather than for now.</summary>
internal readonly record struct ActorRefusal(string Why, bool Gone);
#endif
