namespace Vista.Core.Choreography;

/// <summary>Things the game has, by id and by name, the first of each name kept, found by name as it's typed.</summary>
public sealed class Catalogue<T>
    where T : class
{
    private readonly Dictionary<uint, T> byId;
    private readonly T[] byName;
    private readonly Func<T, string> name;
    private string searched = string.Empty;
    private IReadOnlyList<T> found;

    /// <summary>Holds <paramref name="items"/>, keeping only the first of each name.</summary>
    public Catalogue(IEnumerable<T> items, Func<T, uint> id, Func<T, string> name)
    {
        this.name = name;
        var names = new HashSet<string>(StringComparer.Ordinal);
        byName = [.. items.Where(item => names.Add(name(item))).OrderBy(name, StringComparer.CurrentCultureIgnoreCase)];
        byId = byName.ToDictionary(id);
        found = byName;
    }

    /// <summary>Those whose names contain <paramref name="text"/>, ignoring case, the best matches first and then by name.</summary>
    public IReadOnlyList<T> Search(string text)
    {
        if (text != searched)
            found = EmoteSearch.Of(byName, name, text);
        searched = text;
        return found;
    }

    /// <summary>The one with <paramref name="id"/>, if there is one.</summary>
    public T? Find(uint id) => byId.GetValueOrDefault(id);
}
