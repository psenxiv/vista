using System.Numerics;

namespace Vista.Core.Display;

/// <summary>A straight line on the screen, in pixels.</summary>
public readonly record struct FrameLine(Vector2 From, Vector2 To);
