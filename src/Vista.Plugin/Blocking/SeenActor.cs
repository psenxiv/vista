#if DEBUG
using System.Numerics;

namespace Vista.Plugin.Blocking;

/// <summary>A character in GPose's range now, whether its model is drawn, and where it's seen to stand when it is.</summary>
internal readonly record struct SeenActor(GposeActor Actor, bool Drawn, Vector3 Feet);
#endif
