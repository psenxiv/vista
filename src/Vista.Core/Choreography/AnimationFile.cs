using System.Buffers.Binary;

namespace Vista.Core.Choreography;

/// <summary>How long one of the game's animation files (.pap) plays, read from the timeline it ends with.</summary>
public static class AnimationFile
{
    /// <summary>A Midlander man's race code, whose files every race and sex falls back on.</summary>
    public const int MidlanderMan = 101;

    /// <summary>A Midlander woman's race code, whose files women of a race without their own fall back on.</summary>
    private const int MidlanderWoman = 201;

    private const double FramesPerSecond = 30.0;
    private const int TimelineOffsetAt = 22;
    private const int TimelineHeader = 12;
    private const int EntryHeader = 8;
    private const int LengthAt = 12;

    private static ReadOnlySpan<byte> FileMark => "pap "u8;
    private static ReadOnlySpan<byte> TimelineMark => "TMLB"u8;
    private static ReadOnlySpan<byte> LengthMark => "TMDH"u8;

    /// <summary>Where the game's file for an animation with <paramref name="key"/> may be for <paramref name="race"/>, in the order they're tried: their own, then a Midlander's of the same sex, then a Midlander man's.</summary>
    public static IReadOnlyList<string> Paths(int race, string key)
    {
        // Women's codes have even hundreds.
        var midlander = race / 100 % 2 == 0 ? MidlanderWoman : MidlanderMan;
        int[] races = [race, midlander, MidlanderMan];
        return [.. races.Distinct().Select(from => $"chara/human/c{from:D4}/animation/a0001/bt_common/{key}.pap")];
    }

    /// <summary>The length in seconds of the first animation in <paramref name="file"/>, or null when it isn't a file this can read.</summary>
    public static double? Seconds(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith(FileMark) || Int(file, TimelineOffsetAt) is not { } start)
            return null;
        if (start < 0 || start > file.Length || !file[start..].StartsWith(TimelineMark))
            return null;
        var rest = file[start..];
        for (var at = TimelineHeader; Int(rest, at + 4) is { } size && size >= EntryHeader; )
        {
            if (rest[at..].StartsWith(LengthMark))
                return Length(rest[at..]);
            if (size > rest.Length - at)
                return null;
            at += size;
        }

        return null;
    }

    private static double? Length(ReadOnlySpan<byte> entry)
    {
        if (entry.Length < LengthAt + sizeof(short))
            return null;
        var frames = BinaryPrimitives.ReadInt16LittleEndian(entry[LengthAt..]);
        return frames > 0 ? frames / FramesPerSecond : null;
    }

    private static int? Int(ReadOnlySpan<byte> bytes, int at) =>
        at <= bytes.Length - sizeof(int) ? BinaryPrimitives.ReadInt32LittleEndian(bytes[at..]) : null;
}
