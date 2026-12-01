#if DEBUG
using Dalamud.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Lumina.Excel.Sheets;

namespace Vista.Plugin.Choreography;

/// <summary>Every emote the game has that moves the whole body, by name, and those added most recently.</summary>
internal sealed class EmoteCatalogue
{
    private const int MostRecent = 10;

    /// <summary>The start of the timeline keys of facial expressions, which play over whatever the body is doing.</summary>
    private const string Facial = "facial/";

    private const string BowName = "Bow";

    // In English, as the first ones offered.
    private static readonly string[] FirstNames = ["Wave", BowName, "Cheer", "Clap", "Dance"];

    private readonly Dictionary<uint, GameEmote> byId;
    private readonly GameEmote[] byName;
    private GameEmote[] recent = [];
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

        var english = Plugin.Data.GetExcelSheet<Emote>(ClientLanguage.English);
        foreach (var name in FirstNames)
        {
            var named = english.Where(row => row.Name.ExtractText() == name).Select(row => Find(row.RowId));
            if (named.FirstOrDefault(emote => emote is not null) is not { } emote)
                continue;
            recent = [.. recent, emote];
            if (name == BowName)
                Bow = emote;
        }
    }

    /// <summary>The emotes added last, newest first, and then the ones offered first; adding one makes another list.</summary>
    public IReadOnlyList<GameEmote> Recent => recent;

    /// <summary>The bow, or null when the game has none of that name.</summary>
    public GameEmote? Bow { get; }

    /// <summary>The emotes whose names contain <paramref name="text"/>, ignoring case, by name.</summary>
    public IReadOnlyList<GameEmote> Search(string text)
    {
        if (text != searched)
            found = [.. byName.Where(emote => emote.Name.Contains(text, StringComparison.OrdinalIgnoreCase))];
        searched = text;
        return found;
    }

    /// <summary>The emote with <paramref name="id"/>, if there is one.</summary>
    public GameEmote? Find(uint id) => byId.GetValueOrDefault(id);

    /// <summary>Puts <paramref name="emote"/> first among the recent ones.</summary>
    public void Used(GameEmote emote) =>
        recent = [emote, .. recent.Where(other => other.Id != emote.Id).Take(MostRecent - 1)];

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
