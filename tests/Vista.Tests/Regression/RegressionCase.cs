using Vista.Core.Tracks;

namespace Vista.Tests.Regression;

/// <summary>One track in the camera regression scene and how many snaps it has by design, over every time its playlist entry repeats it.</summary>
internal sealed record RegressionCase(string Name, Track Track, int Snaps, int? Repeats = null);
