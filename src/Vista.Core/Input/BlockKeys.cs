namespace Vista.Core.Input;

/// <summary>What the blocks panel offers keys: it is open with orders editable, an order is selected, and the block gizmo is shown.</summary>
public readonly record struct BlockKeys(bool Open, bool OrderSelected, bool GizmoShown);
