namespace Vista.Core.Display;

/// <summary>Where emotes' badges go beside the mark they're done at: the first clear of a character there and of its own name, the rest clear of each other's names.</summary>
public static class EmoteBadges
{
    /// <summary>How far right of a mark, in pixels at a scale of 1, an emote's name begins at the least, clear of a character there.</summary>
    public const float ClearOfCharacter = 22f;

    // In pixels at a scale of 1: the nearest the first badge's centre is to its mark, the least room a badge takes, and the room between names.
    private const float First = 38f;
    private const float Every = 34f;
    private const float BetweenNames = 12f;

    /// <summary>How far right of its mark, in pixels, the badge goes of an emote whose name is <paramref name="nameWidth"/> wide, after badges taking <paramref name="taken"/> pixels (0 before the first), at <paramref name="scale"/>; and the pixels taken with it.</summary>
    public static (float Offset, float Taken) Next(float taken, float nameWidth, float scale)
    {
        var width = MathF.Max(nameWidth + (BetweenNames * scale), Every * scale);
        var offset =
            taken == 0f
                ? MathF.Max(First * scale, (ClearOfCharacter * scale) + (nameWidth / 2f))
                : taken + (width / 2f);
        return (offset, MathF.Max(offset + (width / 2f), (ClearOfCharacter * scale) + width));
    }
}
