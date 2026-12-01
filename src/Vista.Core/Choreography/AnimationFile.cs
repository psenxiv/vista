using System.Buffers.Binary;

namespace Vista.Core.Choreography;

/// <summary>How long one of the game's animation files (.pap) plays, read from the timeline it ends with.</summary>
public static class AnimationFile
{
    private const double FramesPerSecond = 30.0;
    private const int TimelineOffsetAt = 22;
    private const int TimelineHeader = 12;
    private const int EntryHeader = 8;
    private const int LengthAt = 12;

    private static ReadOnlySpan<byte> FileMark => "pap "u8;
    private static ReadOnlySpan<byte> TimelineMark => "TMLB"u8;
    private static ReadOnlySpan<byte> LengthMark => "TMDH"u8;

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
