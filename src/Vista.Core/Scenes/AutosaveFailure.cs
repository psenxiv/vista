namespace Vista.Core.Scenes;

/// <summary>An autosave that has just started failing, or fails again after another edit: why, and whether to tell the player, who may already know.</summary>
public readonly record struct AutosaveFailure(string Refusal, bool Tell);
