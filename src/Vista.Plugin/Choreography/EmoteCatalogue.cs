using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Lumina.Excel.Sheets;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Every emote the game has that moves the whole body, by name.</summary>
internal sealed class EmoteCatalogue
{
    private readonly Dictionary<uint, GameEmote> byId;
    private readonly GameEmote[] byName;
    private string searched = string.Empty;
    private IReadOnlyList<GameEmote> found;

    /// <summary>Reads the game's emotes.</summary>
    public EmoteCatalogue()
    {
        var rows = Plugin.Data.GetExcelSheet<Emote>().OrderBy(row => row.RowId).ToArray();
        var byKey = new Dictionary<string, (uint Row, ushort Main)>(StringComparer.Ordinal);
        foreach (var row in rows)
            if (KeyOf(row) is { } key)
                byKey.TryAdd(key, (row.RowId, (ushort)row.ActionTimeline[0].RowId));
        var names = new HashSet<string>(StringComparer.Ordinal);
        byId = rows.Select(row => Read(row, byKey))
            .OfType<GameEmote>()
            .Where(emote => names.Add(emote.Name))
            .ToDictionary(emote => emote.Id);
        byName = [.. byId.Values.OrderBy(emote => emote.Name, StringComparer.CurrentCultureIgnoreCase)];
        found = byName;
    }

    /// <summary>The emotes whose names contain <paramref name="text"/>, ignoring case, the best matches first and then by name.</summary>
    public IReadOnlyList<GameEmote> Search(string text)
    {
        if (text != searched)
            found = EmoteSearch.Of(byName, emote => emote.Name, text);
        searched = text;
        return found;
    }

    /// <summary>The emote with <paramref name="id"/>, if there is one.</summary>
    public GameEmote? Find(uint id) => byId.GetValueOrDefault(id);

    /// <summary>A row's main timeline's key, or null for a row with none.</summary>
    internal static string? KeyOf(Emote row) =>
        row.ActionTimeline[0] is { RowId: not 0, ValueNullable: { } timeline } ? timeline.Key.ExtractText() : null;

    /// <summary>A row as an emote played with no target, or null for one with no main timeline or one <see cref="EmoteRules"/> doesn't offer.</summary>
    private static GameEmote? Read(Emote row, Dictionary<string, (uint Row, ushort Main)> byKey)
    {
        if (KeyOf(row) is not { } key)
            return null;
        var mode = (CharacterModes)(row.EmoteMode.ValueNullable?.ConditionMode ?? 0);
        var emote = EmoteRules.Read(
            row.RowId,
            row.Name.ExtractText(),
            key,
            (ushort)row.ActionTimeline[0].RowId,
            (ushort)row.ActionTimeline[1].RowId,
            modeAllowed: mode == default || GposeCharacters.Allowed(mode),
            loopsMode: mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop,
            row.DrawsWeapon
        );
        return emote is null
            ? null
            : EmoteRules.WithoutTarget(emote, key, k => byKey.TryGetValue(k, out var found) ? found : null);
    }
}
