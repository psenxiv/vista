namespace Vista.Core.Scenes;

/// <summary>Reports a failure that keeps happening once, until its reason changes or it clears.</summary>
public sealed class FailureNotices
{
    private string? reported;

    /// <summary>True when <paramref name="failure"/> should be reported, which then counts as reporting it; false when it was the last one reported and hasn't cleared since.</summary>
    public bool Failed(string failure)
    {
        if (failure == reported)
            return false;
        reported = failure;
        return true;
    }

    /// <summary>Records a success, so the next failure is reported whatever its reason.</summary>
    public void Cleared() => reported = null;
}
