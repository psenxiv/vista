namespace Vista.Core.Choreography;

/// <summary>Finds emotes by name as it's typed.</summary>
public static class EmoteSearch
{
    /// <summary>Those of <paramref name="emotes"/> whose name contains <paramref name="text"/>, ignoring case: the one with exactly that name first, then those that start with it, then the rest, each in the order given.</summary>
    public static IReadOnlyList<T> Of<T>(IReadOnlyList<T> emotes, Func<T, string> name, string text) =>
        [
            .. emotes
                .Where(emote => name(emote).Contains(text, StringComparison.OrdinalIgnoreCase))
                .OrderBy(emote =>
                    name(emote).Equals(text, StringComparison.OrdinalIgnoreCase) ? 0
                    : name(emote).StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 1
                    : 2
                ),
        ];

    /// <summary>Those of <paramref name="first"/> and <paramref name="rest"/> whose name contains <paramref name="text"/>, ranked together as <see cref="Of{T}(IReadOnlyList{T}, Func{T, string}, string)"/> ranks them, <paramref name="first"/> leading only among equal matches.</summary>
    public static IReadOnlyList<T> Of<T>(T first, IReadOnlyList<T> rest, Func<T, string> name, string text) =>
        Of([first, .. rest], name, text);
}
