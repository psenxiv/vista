using System.Numerics;
using Vista.Core.Tracks;

namespace Vista.Plugin.Editor;

/// <summary>A shape not yet added, in the world: its track, its anchor and, when its aim shows it, its Look At spot.</summary>
internal sealed record PreviewedShape(Track Track, Anchor Anchor, Vector3? Spot);
