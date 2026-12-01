#if DEBUG
using Dalamud.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Lumina.Excel.Sheets;

namespace Vista.Plugin.Blocking;

/// <summary>The emotes the fixed orders use, found once by their English names; null when the game has none of that name.</summary>
internal sealed class FixedEmotes
{
    public GameEmote? Wave { get; } = Find("Wave");

    public GameEmote? Bow { get; } = Find("Bow");

    public GameEmote? Dance { get; } = Find("Dance");

    /// <summary>The names that weren't found, or null when all were.</summary>
    public string? Missing
    {
        get
        {
            string?[] missing =
            [
                Wave is null ? nameof(Wave) : null,
                Bow is null ? nameof(Bow) : null,
                Dance is null ? nameof(Dance) : null,
            ];
            var names = string.Join(", ", missing.Where(name => name is not null));
            return names.Length == 0 ? null : names;
        }
    }

    /// <summary>The one of these with id <paramref name="id"/>.</summary>
    public GameEmote? ById(uint id)
    {
        GameEmote?[] all = [Wave, Bow, Dance];
        return all.FirstOrDefault(emote => emote?.Id == id);
    }

    private static GameEmote? Find(string name)
    {
        foreach (var row in Plugin.Data.GetExcelSheet<Emote>(ClientLanguage.English))
        {
            if (row.ActionTimeline[0].RowId == 0 || row.Name.ExtractText() != name)
                continue;
            var mode = (CharacterModes)(row.EmoteMode.ValueNullable?.ConditionMode ?? 0);
            return new GameEmote(
                row.RowId,
                (ushort)row.ActionTimeline[0].RowId,
                (ushort)row.ActionTimeline[1].RowId,
                mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop
            );
        }

        return null;
    }
}
#endif
