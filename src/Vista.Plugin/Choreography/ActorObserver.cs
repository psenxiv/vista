using System.Diagnostics;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace Vista.Plugin.Choreography;

/// <summary>Reads what the game made of what was last written to a held actor, and logs it: whether the position held, and what plays in the slot last started. Runs in debug builds only.</summary>
internal sealed unsafe class ActorObserver(int index)
{
    private const float Moved = 0.01f;
    private const long WatchedMilliseconds = 10_000;

    private readonly long began = Environment.TickCount64;
    private Vector3? written;
    private ushort[] started = [];
    private int slot;
    private ushort? odd;
    private int frames;
    private int movedFrames;
    private float furthest;
    private bool moving;
    private bool summed;
    private bool startUnread;

    /// <summary>Notes the position just written.</summary>
    [Conditional("DEBUG")]
    public void Wrote(Vector3 position) => written = position;

    /// <summary>Notes the timelines just started, any of which slot 0 may play.</summary>
    [Conditional("DEBUG")]
    public void Started(params ushort[] timelines) => StartedIn(0, timelines);

    /// <summary>Notes the timelines just started, any of which timeline slot <paramref name="playedIn"/> may play.</summary>
    [Conditional("DEBUG")]
    public void StartedIn(int playedIn, params ushort[] timelines)
    {
        slot = playedIn;
        started = [.. timelines.Where(id => id != 0)];
        odd = null;
        startUnread = true;
    }

    /// <summary>Reads the actor before this frame's writes, so after the game's own update since the last ones.</summary>
    [Conditional("DEBUG")]
    public void Read(Character* character)
    {
        ReadPosition(character->Position);
        var sequencer = &character->Timeline.TimelineSequencer;
        var playing = sequencer->TimelineIds[slot];
        if (startUnread)
            Plugin.Log.Information(
                "[actors] index {Index} after the update: slot {Slot} timeline {Timeline}, speed {Speed}, overall speed {Overall}, mode {Mode}, emote {Emote}",
                index,
                slot,
                playing,
                sequencer->TimelineSpeeds[slot],
                character->Timeline.OverallSpeed,
                character->Mode,
                character->EmoteController.EmoteId
            );
        startUnread = false;

        ushort? now = started.Length == 0 || started.Contains(playing) ? null : playing;
        if (now is not null && now != odd)
            Plugin.Log.Information(
                "[actors] index {Index}: slot {Slot} plays timeline {Timeline}, not {Started:l}",
                index,
                slot,
                playing,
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
                Plugin.Log.Information(
                    "[actors] the game moved index {Index} {Off} y from where it was put",
                    index,
                    off
                );
        }

        moving = off > Moved;
        if (summed || Environment.TickCount64 - began < WatchedMilliseconds)
            return;
        summed = true;
        Plugin.Log.Information(
            "[actors] held index {Index} for {Seconds} s: moved by the game on {Moved} of {Frames} frames, furthest {Furthest} y",
            index,
            WatchedMilliseconds / 1000,
            movedFrames,
            frames,
            furthest
        );
    }

    private static string Names(ushort[] timelines) => string.Join(" or ", timelines);
}
