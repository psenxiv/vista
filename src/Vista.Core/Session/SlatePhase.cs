namespace Vista.Core.Session;

/// <summary>What the slate is showing.</summary>
public enum SlatePhase
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>The whole seconds left before the playlist plays.</summary>
    CountIn,

    /// <summary>The flash the playlist plays after.</summary>
    StartFlash,

    /// <summary>The flash as the playlist finishes.</summary>
    EndFlash,
}
