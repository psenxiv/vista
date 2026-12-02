namespace Vista.Core.Choreography;

/// <summary>What the Timeline's rows must do to be in step with the scene.</summary>
public enum FollowOutcome
{
    /// <summary>Nothing: they agree, any change of the rows written into the scene.</summary>
    InStep,

    /// <summary>Read the selected choreography again, keeping what's selected: the anchor moved or the choreographies changed under the rows.</summary>
    Reload,

    /// <summary>Read the choreography selected instead, with nothing selected.</summary>
    Switch,

    /// <summary>Read the loaded scene's selected choreography, with nothing selected, and forget every step to undo.</summary>
    Load,
}
