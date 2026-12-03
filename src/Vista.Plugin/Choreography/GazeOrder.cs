using System.Numerics;

namespace Vista.Plugin.Choreography;

/// <summary>Where an actor looks: the game object id of the character to target and look at, or the point to look at, both null for nobody.</summary>
internal readonly record struct GazeOrder(ulong? Character, Vector3? Point);
