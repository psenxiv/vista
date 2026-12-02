using System.Buffers.Binary;
using System.Text;
using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class AnimationFileTests
{
    // A file is "pap ", with the timeline's offset at byte 22. The timeline is "TMLB" and 8 more bytes, then entries:
    // a four-letter mark, the entry's size, and for TMDH four bytes and then the length in 30ths of a second.
    private const int Timeline = 32;

    [Theory]
    [InlineData(115, 3.8333333)] // Wave on a Midlander man: 115 / 30.
    [InlineData(278, 9.2666667)] // Dance on a Lalafell: 278 / 30.
    [InlineData(1, 0.0333333)] // One frame: 1 / 30.
    public void TheLengthIsInThirtiethsOfASecond(short frames, double seconds) =>
        Assert.Equal(seconds, AnimationFile.Seconds(File(Entry("TMDH", 16, frames)))!.Value, 0.000001);

    [Fact]
    public void EntriesBeforeTheLengthAreSkipped() =>
        Assert.Equal(2.0, AnimationFile.Seconds(File(Entry("TMPP", 12, 0), Entry("TMDH", 16, 60)))!.Value, 0.000001);

    [Fact]
    public void ALengthEntryCanEndTheFile() =>
        Assert.Equal(2.0, AnimationFile.Seconds(File(Entry("TMDH", 14, 60)))!.Value, 0.000001);

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void ALengthOfNothingIsNone(short frames) =>
        Assert.Null(AnimationFile.Seconds(File(Entry("TMDH", 16, frames))));

    [Fact]
    public void AnythingElseHasNoLength()
    {
        var whole = File(Entry("TMDH", 16, 60));
        Assert.Null(AnimationFile.Seconds([]));
        Assert.Null(AnimationFile.Seconds(File()));
        Assert.Null(AnimationFile.Seconds(File(Entry("TMPP", 12, 0))));
        Assert.Null(AnimationFile.Seconds(Changed(whole, 0, (byte)'x')));
        Assert.Null(AnimationFile.Seconds(Changed(whole, Timeline, (byte)'x')));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(4)]
    public void ATimelineThatIsntThereHasNoLength(int offset)
    {
        var file = File(Entry("TMDH", 16, 60));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(22), offset);
        Assert.Null(AnimationFile.Seconds(file));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-8)]
    [InlineData(int.MaxValue)]
    public void AnEntryOfAnImpossibleSizeEndsTheSearch(int size)
    {
        var file = File(Entry("TMPP", 12, 0), Entry("TMDH", 16, 60));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(Timeline + 12 + 4), size);
        Assert.Null(AnimationFile.Seconds(file));
    }

    [Fact]
    public void AFileCutShortHasNoLength()
    {
        // The length's last byte is at 32 + 12 + 12 + 1 = 57, so 58 bytes are needed.
        var whole = File(Entry("TMDH", 14, 60));
        Assert.Equal(58, whole.Length);
        for (var length = 0; length < whole.Length; length++)
            Assert.Null(AnimationFile.Seconds(whole.AsSpan(0, length)));
    }

    [Theory]
    // An Au Ra woman (1401, an even hundred) falls back on a Midlander woman's file and then a man's.
    [InlineData(1401, new[] { "c1401", "c0201", "c0101" })]
    // An Au Ra man (1301, an odd hundred) falls back on a Midlander man's only.
    [InlineData(1301, new[] { "c1301", "c0101" })]
    // A Midlander woman falls back on a man's.
    [InlineData(201, new[] { "c0201", "c0101" })]
    // A Midlander man has his own file only, tried once.
    [InlineData(101, new[] { "c0101" })]
    public void AnAnimationsFileIsLookedForInTheRaceAndThenAMidlanders(int race, string[] folders) =>
        Assert.Equal(
            folders.Select(folder => $"chara/human/{folder}/animation/a0001/bt_common/emote/hello.pap"),
            AnimationFile.Paths(race, "emote/hello")
        );

    private static byte[] File(params byte[][] entries)
    {
        var header = new byte[Timeline];
        "pap "u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(22), Timeline);
        var timeline = new byte[12];
        "TMLB"u8.CopyTo(timeline);
        return [.. header, .. timeline, .. entries.SelectMany(entry => entry)];
    }

    private static byte[] Entry(string mark, int size, short frames)
    {
        var entry = new byte[size];
        Encoding.ASCII.GetBytes(mark).CopyTo(entry, 0);
        BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(4), size);
        if (mark == "TMDH")
            BinaryPrimitives.WriteInt16LittleEndian(entry.AsSpan(12), frames);
        return entry;
    }

    private static byte[] Changed(byte[] file, int at, byte to)
    {
        var changed = (byte[])file.Clone();
        changed[at] = to;
        return changed;
    }

    [Fact]
    public void AnEntryThatIsOnlyItsMarkAndSizeIsSkipped() =>
        Assert.Equal(2.0, AnimationFile.Seconds(File(Entry("TMXX", 8, 0), Entry("TMDH", 16, 60)))!.Value, 0.000001);
}
