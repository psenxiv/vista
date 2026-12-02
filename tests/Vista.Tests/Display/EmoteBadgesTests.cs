using Vista.Core.Display;
using Xunit;

namespace Vista.Tests.Display;

public class EmoteBadgesTests
{
    private const float Tolerance = 1e-4f;

    private static void Is(float offset, float taken, (float Offset, float Taken) placed)
    {
        Assert.Equal(offset, placed.Offset, Tolerance);
        Assert.Equal(taken, placed.Taken, Tolerance);
    }

    // A badge takes its name's width and 12 px, at least 34. The first goes 38 px along, or further to have its name start 22 px along; each takes up to the right of its room, and at least 22 px and its room.

    [Fact]
    public void AShortNameIsAsNearAsTheFirstBadgeGoes() =>
        // Room max(10 + 12, 34) = 34; along max(38, 22 + 5) = 38; taken max(38 + 17, 22 + 34) = 56.
        Is(38f, 56f, EmoteBadges.Next(0f, 10f, 1f));

    [Fact]
    public void ALongNameMovesTheFirstBadgeClearOfTheCharacter() =>
        // Room 100 + 12 = 112; along max(38, 22 + 50) = 72; taken max(72 + 56, 22 + 112) = 134.
        Is(72f, 134f, EmoteBadges.Next(0f, 100f, 1f));

    [Fact]
    public void BadgesInARowAreClearOfEachOthersNames()
    {
        // 38 along, taking 56, as alone.
        var first = EmoteBadges.Next(0f, 10f, 1f);
        // Room 112, so 56 + 56 = 112 along; taken max(112 + 56, 22 + 112) = 168.
        var second = EmoteBadges.Next(first.Taken, 100f, 1f);
        // Room 34, so 168 + 17 = 185 along; taken max(185 + 17, 22 + 34) = 202.
        var third = EmoteBadges.Next(second.Taken, 10f, 1f);

        Is(38f, 56f, first);
        Is(112f, 168f, second);
        Is(185f, 202f, third);
    }

    [Fact]
    public void TheGapsGrowWithTheScale() =>
        // At 2: room max(10 + 24, 68) = 68; along max(76, 44 + 5) = 76; taken max(76 + 34, 44 + 68) = 112.
        Is(76f, 112f, EmoteBadges.Next(0f, 10f, 2f));

    [Fact]
    public void ALongNamesRoomAndClearanceGrowWithTheScale() =>
        // At 2: room max(100 + 24, 68) = 124; along max(76, 44 + 50) = 94; taken max(94 + 62, 44 + 124) = 168.
        Is(94f, 168f, EmoteBadges.Next(0f, 100f, 2f));
}
