namespace Vista.Core.Scenes;

/// <summary>Reports a failure that keeps happening once, until its reason changes or it clears.</summary>
public sealed class FailureNotices
{
    private string? reported;

    /// <summary>What to tell the player about <paramref name="failure"/>, or null when it was the last one reported and hasn't cleared since.</summary>
    public string? Failed(string failure)
    {
        if (failure == reported)
            return null;
        reported = failure;
        return failure;
    }

    /// <summary>Records a success, so the next failure is reported whatever its reason.</summary>
    public void Cleared() => reported = null;
}
