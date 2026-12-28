namespace Vista.Core.Scenes;

/// <summary>Checks and suggests scene and preset names, which are also their file names, and track, playlist and choreography names.</summary>
public static class SceneNames
{
    /// <summary>The longest name, in characters, after trimming.</summary>
    public const int MaxLength = 100;

    private const string Unusable = "That name can't be used as a file name.";
    private const string NoDoubleHash = "That name can't contain ##.";

    private static readonly HashSet<char> Forbidden = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> Devices = new(
        [
            "CON",
            "PRN",
            "AUX",
            "NUL",
            "COM1",
            "COM2",
            "COM3",
            "COM4",
            "COM5",
            "COM6",
            "COM7",
            "COM8",
            "COM9",
            "LPT1",
            "LPT2",
            "LPT3",
            "LPT4",
            "LPT5",
            "LPT6",
            "LPT7",
            "LPT8",
            "LPT9",
        ],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>Why the trimmed <paramref name="name"/> is blank or too long, or null; all a track name is checked for.</summary>
    public static string? LengthRefusal(string name) =>
        name.Trim().Length == 0 ? "Enter a name." : TooLongRefusal(name);

    /// <summary>Why the trimmed <paramref name="name"/> is longer than <paramref name="most"/> characters, or null; a blank one passes.</summary>
    public static string? TooLongRefusal(string name, int most = MaxLength) =>
        name.Trim().Length > most ? "That name is too long." : null;

    /// <summary>Why the trimmed <paramref name="name"/> can't be a file name, or null when it can.</summary>
    public static string? Refusal(string name)
    {
        if (LengthRefusal(name) is { } refusal)
            return refusal;
        var trimmed = name.Trim();
        if (trimmed.Any(c => char.IsControl(c) || Forbidden.Contains(c)))
            return Unusable;
        if (trimmed.EndsWith('.') || Devices.Contains(trimmed))
            return Unusable;
        return trimmed.Contains("##", StringComparison.Ordinal) ? NoDoubleHash : null;
    }

    /// <summary>Why <paramref name="name"/> can't be one of <paramref name="names"/>, a scene's playlists' or choreographies', or null: <paramref name="taken"/> when another has it, though the one renamed may take any case of its <paramref name="own"/>.</summary>
    public static string? ListRefusal(string name, IEnumerable<string> names, string? own, string taken)
    {
        var same = own is not null && string.Equals(name.Trim(), own, StringComparison.OrdinalIgnoreCase);
        return LengthRefusal(name) ?? (!same && Taken(name, names) ? taken : null);
    }

    /// <summary>Why <paramref name="name"/> can't name a preset, or null, and whether it replaces one of <paramref name="presets"/>.</summary>
    public static (string? Refusal, bool Replaces) PresetCheck(string name, IEnumerable<string> presets)
    {
        var refusal = Refusal(name);
        return (refusal, refusal is null && Taken(name, presets));
    }

    /// <summary>True when a name in <paramref name="existing"/> matches the trimmed <paramref name="name"/>, ignoring case.</summary>
    public static bool Taken(string name, IEnumerable<string> existing)
    {
        var trimmed = name.Trim();
        return existing.Any(e => string.Equals(e, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The first of "stem 1", "stem 2", … that is not taken.</summary>
    public static string NextFree(string stem, IEnumerable<string> existing)
    {
        var names = existing.ToList();
        for (var n = 1; ; n++)
        {
            var candidate = $"{stem} {n}";
            if (!Taken(candidate, names))
                return candidate;
        }
    }

    /// <summary><paramref name="name"/> if it is not taken, else the first of "name 2", "name 3", … that is not.</summary>
    public static string Numbered(string name, IEnumerable<string> existing)
    {
        var names = existing.ToList();
        if (!Taken(name, names))
            return name;
        for (var n = 2; ; n++)
        {
            var candidate = $"{name} {n}";
            if (!Taken(candidate, names))
                return candidate;
        }
    }

    /// <summary>"name copy", then "name copy 2", "name copy 3", …, the first not taken.</summary>
    public static string CopyOf(string name, IEnumerable<string> existing) => Numbered($"{name} copy", existing);
}
