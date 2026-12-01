using System.Numerics;

namespace Vista.Core.Blocking;

/// <summary>Where a character starts, in world yalms and radians about Y (0 facing +Z, increasing towards +X, their left), and their orders.</summary>
public sealed record Actor(Vector3 Position, float Rotation, IReadOnlyList<Order> Orders);
