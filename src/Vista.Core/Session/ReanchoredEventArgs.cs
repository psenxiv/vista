using Vista.Core.Tracks;

namespace Vista.Core.Session;

/// <summary>The scene anchor the choreographies were re-expressed from, and the one they were re-expressed against.</summary>
public sealed class ReanchoredEventArgs(Anchor from, Anchor to) : EventArgs
{
    public Anchor From { get; } = from;

    public Anchor To { get; } = to;
}
