using System.Numerics;
using Vista.Core.Tracks;

namespace Vista.Plugin.Editor;

/// <summary>Where a drag of a shape preview's gizmo moved its anchor or its Look At spot to, in the world; null for whichever wasn't dragged.</summary>
internal readonly record struct ShapeDrag(Anchor? Anchor, Vector3? Spot);
