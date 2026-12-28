#if DEBUG
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>The frames a check has judged, each for one of the <paramref name="parts"/> that must all be judged, and the first that failed.</summary>
internal sealed class SelfTestFrames(string check, IReadOnlyList<string> parts)
{
    private readonly Dictionary<string, int> judged = parts.ToDictionary(part => part, _ => 0, StringComparer.Ordinal);
    private string? firstFailure;

    /// <summary>How many frames were judged, each part's its own.</summary>
    public int Judged => judged.Values.Sum();

    /// <summary>How many of them failed.</summary>
    public int Failed { get; private set; }

    /// <summary>Counts a frame of <paramref name="part"/> at <paramref name="time"/> seconds, which failed when there's something <paramref name="wrong"/>.</summary>
    public void Judge(string part, double time, string? wrong)
    {
        judged[part] = judged.GetValueOrDefault(part) + 1;
        if (wrong is null)
            return;
        Failed++;
        firstFailure ??= Invariant($"{part} at {time:0.00} s: {wrong}");
    }

    /// <summary>The check's result: a failure when a frame failed or a part had fewer than <paramref name="least"/> judged, else a pass with <paramref name="detail"/>.</summary>
    public SelfTestResult Result(string detail, int least = 1)
    {
        var frames = Judged == 1 ? "1 frame" : Invariant($"{Judged} frames");
        if (firstFailure is not null)
            return SelfTestResult.Fail(check, $"{frames} judged, {Failed} failed; first failure: {firstFailure}");
        foreach (var part in parts)
            if (judged[part] < least)
                return SelfTestResult.Fail(
                    check,
                    judged[part] == 0
                        ? $"no frames judged for {part}"
                        : Invariant($"{judged[part]} of {least} frames judged for {part}")
                );
        return SelfTestResult.Pass(check, $"{frames}; {detail}");
    }
}
#endif
