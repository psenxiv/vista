namespace Vista.Core.Choreography;

/// <summary>Things the game has, each found by id, and those offered found by name as it's typed, the first offered of each name kept.</summary>
public sealed class Catalogue<T>
    where T : class
{
    private readonly Dictionary<uint, T> byId = [];
    private readonly T[] byName;
    private readonly Func<T, string> name;
    private string searched = string.Empty;
    private IReadOnlyList<T> found;

    /// <summary>Holds <paramref name="items"/>, searching only those <paramref name="offered"/> picks, every one unless given, and only the first of each name among them.</summary>
    public Catalogue(IEnumerable<T> items, Func<T, uint> id, Func<T, string> name, Func<T, bool>? offered = null)
    {
        this.name = name;
        var all = items.ToArray();
        foreach (var item in all)
            byId.TryAdd(id(item), item);
        var names = new HashSet<string>(StringComparer.Ordinal);
        byName =
        [
            .. all.Where(item => (offered?.Invoke(item) ?? true) && names.Add(name(item)))
                .OrderBy(name, StringComparer.CurrentCultureIgnoreCase),
        ];
        found = byName;
    }

    /// <summary>The offered ones whose names contain <paramref name="text"/>, ignoring case, the best matches first and then by name.</summary>
    public IReadOnlyList<T> Search(string text)
    {
        if (text != searched)
            found = EmoteSearch.Of(byName, name, text);
        searched = text;
        return found;
    }

    /// <summary>The one with <paramref name="id"/>, if there is one, offered or not.</summary>
    public T? Find(uint id) => byId.GetValueOrDefault(id);
}
