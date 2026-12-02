namespace Vista.Core.Input;

/// <summary>What the timeline offers keys: it is open with actions editable, an action, or a placed row with none, is selected and can be deleted, and its gizmo is shown.</summary>
public readonly record struct TimelineKeys(bool Open, bool CanDelete, bool GizmoShown);
