#if DEBUG
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>The largest error a check has read, and whose and when it was.</summary>
internal sealed class SelfTestWorst(string unit)
{
    private string? where;

    /// <summary>The largest so far, 0 before any.</summary>
    public float Off { get; private set; }

    /// <summary>Notes that <paramref name="part"/> was <paramref name="off"/> at <paramref name="time"/> seconds.</summary>
    public void See(string part, double time, float off)
    {
        if (where is not null && !(off > Off))
            return;
        (Off, where) = (off, Invariant($"{part} at {time:0.00} s"));
    }

    /// <summary>The largest error with where it was, for the log.</summary>
    public override string ToString() => where is null ? "none read" : Invariant($"{Off:0.0000} {unit} ({where})");
}
#endif
