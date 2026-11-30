namespace Vista.Core.Session;

/// <summary>The count-in and flash before Live's playlist plays, and the flash as it finishes.</summary>
public sealed class Slate
{
    private double left;
    private double flashSeconds;
    private bool chimes;
    private SlateCue? cue;

    /// <summary>What's showing.</summary>
    public SlatePhase Phase { get; private set; }

    /// <summary>The whole seconds left in the count-in, rounded up; 0 otherwise.</summary>
    public int Count => Phase == SlatePhase.CountIn ? (int)Math.Ceiling(left) : 0;

    /// <summary>True while the playlist waits on its first frame: in the count-in and the start flash.</summary>
    public bool Holding => Phase is SlatePhase.CountIn or SlatePhase.StartFlash;

    /// <summary>The cue waiting to be sounded, once; null without chimes.</summary>
    public SlateCue? TakeCue()
    {
        var taken = cue;
        cue = null;
        return taken;
    }

    /// <summary>Begins the count-in, or the start flash with no count-in.</summary>
    public void BeginStart(SlateSettings settings)
    {
        Keep(settings);
        var countIn = SlateLimits.ClampCountIn(settings.CountIn);
        if (countIn > 0)
            Show(SlatePhase.CountIn, countIn, SlateCue.Tick);
        else
            Show(SlatePhase.StartFlash, flashSeconds, SlateCue.StartFlash);
    }

    /// <summary>Begins the end flash.</summary>
    public void BeginEnd(SlateSettings settings)
    {
        Keep(settings);
        Show(SlatePhase.EndFlash, flashSeconds, SlateCue.EndFlash);
    }

    /// <summary>Shows nothing, and drops a waiting cue.</summary>
    public void Cancel()
    {
        Phase = SlatePhase.None;
        cue = null;
    }

    /// <summary>Moves on by <paramref name="dt"/>, ending at most one phase and dropping the time left over; true on the call the start flash ends.</summary>
    public bool Advance(float dt)
    {
        if (Phase == SlatePhase.None || !float.IsFinite(dt) || dt <= 0f)
            return false;

        var count = Count;
        left -= dt;
        if (left > 0.0)
        {
            if (Count != count)
                Signal(SlateCue.Tick);
            return false;
        }

        if (Phase == SlatePhase.CountIn)
        {
            Show(SlatePhase.StartFlash, flashSeconds, SlateCue.StartFlash);
            return false;
        }

        var started = Phase == SlatePhase.StartFlash;
        Phase = SlatePhase.None;
        return started;
    }

    /// <summary>Keeps what a slate's later phases need from the settings it began with.</summary>
    private void Keep(SlateSettings settings)
    {
        flashSeconds = SlateLimits.ClampFlash(settings.FlashMilliseconds) / 1000.0;
        chimes = settings.Chimes;
    }

    private void Show(SlatePhase phase, double seconds, SlateCue signal)
    {
        Phase = phase;
        left = seconds;
        Signal(signal);
    }

    private void Signal(SlateCue signal) => cue = chimes ? signal : null;
}
