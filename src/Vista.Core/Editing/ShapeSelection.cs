using System.Numerics;

namespace Vista.Core.Editing;

/// <summary>Which of a shape preview's marks has the gizmo: its anchor or its Look At point.</summary>
public sealed class ShapeSelection
{
    /// <summary>True while the Look At point is selected, false while the anchor is.</summary>
    public bool LookAt { get; private set; }

    /// <summary>Selects the one that isn't selected.</summary>
    public void Switch() => LookAt = !LookAt;

    /// <summary>Goes back to the anchor unless the Look At point is shown.</summary>
    public void Keep(bool lookAtShown) => LookAt &= lookAtShown;

    /// <summary>Where the mark that isn't selected is, to be clicked, or null when there's only the anchor.</summary>
    public Vector3? Other(Vector3 anchor, Vector3? spot) => LookAt ? anchor : spot;
}
