namespace Vista.Core.Session;

/// <summary>The stamps that put the edits, undos and redos of several histories in the order they were made.</summary>
public sealed class EditOrder
{
    private long last;

    /// <summary>The latest edit's stamp, or 0 before any; undoing and redoing aren't edits.</summary>
    public long LastEdit { get; private set; }

    /// <summary>A stamp one more than any before it.</summary>
    public long Next() => ++last;

    /// <summary>True when a history whose next step has <paramref name="stamp"/> goes before another's, with null for one with no step.</summary>
    public static bool GoesFirst(long? stamp, long? other) => stamp is { } mine && mine > (other ?? long.MinValue);

    /// <summary>The next stamp, given to an edit.</summary>
    internal long NextEdit() => LastEdit = Next();
}
