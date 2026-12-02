#if DEBUG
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
        var names = new HashSet<string>(StringComparer.Ordinal);
        byId = Plugin
            .Data.GetExcelSheet<Emote>()
            .OrderBy(row => row.RowId)
            .Select(Read)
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

    /// <summary>A row as an emote, or null for one with no main timeline or one <see cref="EmoteRules"/> doesn't offer.</summary>
    private static GameEmote? Read(Emote row)
    {
        var main = row.ActionTimeline[0];
        if (main.RowId == 0 || main.ValueNullable is not { } timeline)
            return null;
        var mode = (CharacterModes)(row.EmoteMode.ValueNullable?.ConditionMode ?? 0);
        return EmoteRules.Read(
            row.RowId,
            row.Name.ExtractText(),
            timeline.Key.ExtractText(),
            (ushort)main.RowId,
            (ushort)row.ActionTimeline[1].RowId,
            modeAllowed: mode == default || GposeCharacters.Allowed(mode),
            loopsMode: mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop,
            row.DrawsWeapon
        );
    }
}
#endif
