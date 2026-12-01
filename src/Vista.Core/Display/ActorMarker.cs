using System.Numerics;

namespace Vista.Core.Display;

/// <summary>Something of an actor's drawn in the world that can be clicked: their character, with no row or their row's, or where the row starts or an action of it happens.</summary>
public readonly record struct ActorMarker(Vector2? Screen, int? Row, int? Action, bool IsCharacter);
