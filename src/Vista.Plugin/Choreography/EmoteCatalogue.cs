#if DEBUG
using Dalamud.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Lumina.Excel.Sheets;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Every emote the game has that moves the whole body, by name.</summary>
internal sealed class EmoteCatalogue
{
    /// <summary>The start of the timeline keys of facial expressions, which play over whatever the body is doing.</summary>
    private const string Facial = "facial/";

    private const string BowName = "Bow";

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

        // Its name in English.
        var english = Plugin.Data.GetExcelSheet<Emote>(ClientLanguage.English);
        Bow = english
            .Where(row => row.Name.ExtractText() == BowName)
            .Select(row => Find(row.RowId))
            .FirstOrDefault(emote => emote is not null);
    }

    /// <summary>The bow, or null when the game has none of that name.</summary>
    public GameEmote? Bow { get; }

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

    /// <summary>A row as an emote, or null for one with no name, no main timeline or only a face's, one that puts the character in a mode that can't be left, or one played once after an opening, which can't be run again as a whole.</summary>
    private static GameEmote? Read(Emote row)
    {
        var name = row.Name.ExtractText();
        var main = row.ActionTimeline[0];
        if (name.Length == 0 || main.RowId == 0 || main.ValueNullable is not { } timeline)
            return null;
        if (timeline.Key.ExtractText().StartsWith(Facial, StringComparison.Ordinal))
            return null;
        var mode = (CharacterModes)(row.EmoteMode.ValueNullable?.ConditionMode ?? 0);
        var loops = mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop;
        var intro = (ushort)row.ActionTimeline[1].RowId;
        if ((mode != default && !GposeCharacters.Allowed(mode)) || (!loops && intro != 0))
            return null;
        return new GameEmote(row.RowId, name, (ushort)main.RowId, intro, loops);
    }
}
#endif
