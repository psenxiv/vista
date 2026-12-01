#if DEBUG
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace Vista.Plugin.Blocking;

/// <summary>Reads what the game made of what was last written to the held actor, and logs it: whether the position held, and what plays in slot 0.</summary>
internal sealed unsafe class ActorObserver
{
    private const float Moved = 0.01f;
    private const long WatchedMilliseconds = 10_000;

    private readonly long began = Environment.TickCount64;
    private Vector3? written;
    private ushort[] started = [];
    private ushort? odd;
    private int frames;
    private int movedFrames;
    private float furthest;
    private bool moving;
    private bool summed;
    private bool startUnread;

    /// <summary>What the window says of slot 0 when it isn't playing what was started; otherwise null.</summary>
    public string? Note => odd is { } id ? $"Slot 0 plays timeline {id}, not {Names(started)}" : null;

    /// <summary>Notes the position just written.</summary>
    public void Wrote(Vector3 position) => written = position;

    /// <summary>Notes the timelines just started, any of which slot 0 may play.</summary>
    public void Started(params ushort[] timelines)
    {
        started = [.. timelines.Where(id => id != 0)];
        odd = null;
        startUnread = true;
    }

    /// <summary>Reads the actor before this frame's writes, so after the game's own update since the last ones.</summary>
    public void Read(Character* character)
    {
        ReadPosition(character->Position);
        var sequencer = &character->Timeline.TimelineSequencer;
        var slot0 = sequencer->TimelineIds[0];
        if (startUnread)
            Plugin.Log.Information(
                "[blocking] after the update: slot 0 timeline {Timeline}, speed {Speed}, overall speed {Overall}, mode {Mode}, emote {Emote}",
                slot0,
                sequencer->TimelineSpeeds[0],
                character->Timeline.OverallSpeed,
                character->Mode,
                character->EmoteController.EmoteId
            );
        startUnread = false;

        ushort? now = started.Length == 0 || started.Contains(slot0) ? null : slot0;
        if (now is not null && now != odd)
            Plugin.Log.Information(
                "[blocking] slot 0 plays timeline {Timeline}, not {Started:l}",
                slot0,
                Names(started)
            );
        odd = now;
    }

    private void ReadPosition(Vector3 position)
    {
        if (written is not { } expected)
            return;
        var off = Vector3.Distance(position, expected);
        frames++;
        furthest = MathF.Max(furthest, off);
        if (off > Moved)
        {
            movedFrames++;
            if (!moving)
                Plugin.Log.Information("[blocking] the game moved the actor {Off} y from where it was put", off);
        }

        moving = off > Moved;
        if (summed || Environment.TickCount64 - began < WatchedMilliseconds)
            return;
        summed = true;
        Plugin.Log.Information(
            "[blocking] held for 10 s: moved by the game on {Moved} of {Frames} frames, furthest {Furthest} y",
            movedFrames,
            frames,
            furthest
        );
    }

    private static string Names(ushort[] timelines) => string.Join(" or ", timelines);
}
#endif
