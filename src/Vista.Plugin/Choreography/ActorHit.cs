namespace Vista.Plugin.Choreography;

/// <summary>What of an actor's is under the mouse in the world: their character, or a row's start, or an action of it.</summary>
internal readonly record struct ActorHit(GposeCharacter? Character, int? Row, int? Action);
