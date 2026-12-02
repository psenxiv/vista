namespace Vista.Core.Display;

/// <summary>A block on a timeline row as it's drawn, from <paramref name="Start"/> to <paramref name="End"/> seconds, and whether its edges can be dragged.</summary>
public readonly record struct DrawnBlock(double Start, double End, bool Resizable);
