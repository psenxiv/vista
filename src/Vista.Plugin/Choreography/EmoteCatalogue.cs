using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Lumina.Excel.Sheets;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Every emote the game has that moves the whole body, by name, and each kind of seat's own.</summary>
internal sealed class EmoteCatalogue
{
    /// <summary>An emote's ActionTimeline entry for its version seated on the ground.</summary>
    private const int GroundTimeline = 2;

    /// <summary>An emote's ActionTimeline entry for its version seated in a chair.</summary>
    private const int ChairTimeline = 3;

    private readonly Catalogue<GameEmote> emotes;
    private readonly Dictionary<SeatKind, SeatEmotes> seats = [];

    /// <summary>Reads the game's emotes.</summary>
    public EmoteCatalogue()
    {
        var rows = Plugin.Data.GetExcelSheet<Emote>().OrderBy(row => row.RowId).ToArray();
        var byKey = new Dictionary<string, (uint Row, ushort Main, ushort ChairMain, ushort GroundMain)>(
            StringComparer.Ordinal
        );
        foreach (var row in rows)
            if (KeyOf(row) is { } key)
                byKey.TryAdd(key, (row.RowId, (ushort)row.ActionTimeline[0].RowId, Chair(row), Ground(row)));
        emotes = new Catalogue<GameEmote>(
            rows.Select(row => Read(row, byKey)).OfType<GameEmote>(),
            emote => emote.Id,
            emote => emote.Name,
            emote => emote.Offered
        );
        foreach (var kind in Enum.GetValues<SeatKind>())
            if (SeatsOf(kind, rows) is { } seat)
                seats[kind] = seat;
    }

    /// <summary>The offered emotes whose names contain <paramref name="text"/>, ignoring case, the best matches first and then by name.</summary>
    public IReadOnlyList<GameEmote> Search(string text) => emotes.Search(text);

    /// <summary>The emote with <paramref name="id"/>, offered or not, if there is one.</summary>
    public GameEmote? Find(uint id) => emotes.Find(id);

    /// <summary>The sit, stand-up and poses of <paramref name="kind"/>, or null when the game's data has none.</summary>
    public SeatEmotes? Seats(SeatKind kind) => seats.GetValueOrDefault(kind);

    /// <summary>A row's main timeline's key, or null for a row with none.</summary>
    internal static string? KeyOf(Emote row) =>
        row.ActionTimeline[0] is { RowId: not 0, ValueNullable: { } timeline } ? timeline.Key.ExtractText() : null;

    /// <summary>The main timeline of a row's chair version, 0 for none.</summary>
    private static ushort Chair(Emote row) => (ushort)row.ActionTimeline[ChairTimeline].RowId;

    /// <summary>The main timeline of a row's ground version, 0 for none.</summary>
    private static ushort Ground(Emote row) => (ushort)row.ActionTimeline[GroundTimeline].RowId;

    /// <summary>A row as an emote played with no target, or null for one with no main timeline or one <see cref="EmoteRules"/> doesn't know.</summary>
    private static GameEmote? Read(
        Emote row,
        Dictionary<string, (uint Row, ushort Main, ushort ChairMain, ushort GroundMain)> byKey
    )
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
            row.EmoteMode.RowId,
            modeAllowed: mode == default || GposeCharacters.Allowed(mode),
            loopsMode: mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop,
            row.DrawsWeapon
        );
        return emote is null
            ? null
            : EmoteRules.WithoutTarget(
                emote with
                {
                    ChairMain = Chair(row),
                    GroundMain = Ground(row),
                    AimedChairMain = Chair(row),
                    AimedGroundMain = Ground(row),
                },
                key,
                k => byKey.TryGetValue(k, out var found) ? found : null
            );
    }

    /// <summary>The start and end emotes of <paramref name="kind"/>'s emote mode and the poses in it, or null when the game has no such mode.</summary>
    private static SeatEmotes? SeatsOf(SeatKind kind, Emote[] rows)
    {
        if (Plugin.Data.GetExcelSheet<EmoteMode>().GetRowOrDefault(EmoteRules.ModeOf(kind)) is not { } mode)
            return null;
        var poses = rows.Where(row => row.EmoteMode.RowId == mode.RowId)
            .Select(row => (row.RowId, Pose: KeyOf(row) is { } key ? EmoteRules.SeatPose(key) : null))
            .Where(row => row.Pose?.Kind == kind)
            .OrderBy(row => row.Pose!.Value.Number)
            .Select(row => row.RowId)
            .ToArray();
        return new SeatEmotes(mode.StartEmote.RowId, mode.EndEmote.RowId, poses);
    }
}
