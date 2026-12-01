namespace Vista.Core.Input;

/// <summary>What the timeline offers keys: it is open with actions editable, an action is selected, and the block gizmo is shown.</summary>
public readonly record struct TimelineKeys(bool Open, bool ActionSelected, bool GizmoShown);
