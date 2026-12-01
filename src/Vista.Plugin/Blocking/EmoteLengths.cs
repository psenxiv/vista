#if DEBUG
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using Lumina.Excel.Sheets;
using Vista.Core.Blocking;

namespace Vista.Plugin.Blocking;

/// <summary>How long one run of an emote takes a character of one race and sex, from the game's own animation files.</summary>
internal sealed class EmoteLengths
{
    /// <summary>One run of an emote whose file isn't found, in seconds.</summary>
    private const double Unknown = 3.0;

    // Midlander men's and women's, which the races without a file of their own use.
    private const int Man = 101;
    private const int Woman = 201;

    private readonly int race;
    private readonly Dictionary<uint, EmoteRun> known = [];

    private EmoteLengths(int race) => this.race = race;

    /// <summary>The lengths for the race of <paramref name="actor"/>, or a Midlander man's when it has none.</summary>
    public static unsafe EmoteLengths For(GposeActor actor)
    {
        if (!GposeActors.TryFind(actor, out var character, out _))
            return new EmoteLengths(Man);
        var drawn = character->DrawObject;
        var human =
            drawn->Object.GetObjectType() == ObjectType.CharacterBase
            && ((CharacterBase*)drawn)->GetModelType() == CharacterBase.ModelType.Human;
        return new EmoteLengths(human ? ((Human*)drawn)->RaceSexId : Man);
    }

    /// <summary>How long <paramref name="emote"/> takes.</summary>
    public EmoteRun Of(GameEmote emote)
    {
        if (known.TryGetValue(emote.Id, out var run))
            return run;
        var main = Read(emote.Main);
        var found = new EmoteRun(Read(emote.Intro) ?? 0.0, main ?? Unknown);
        Plugin.Log.Information(
            "[blocking] emote {Emote} takes race {Race} {Opening:0.00} s and then {Seconds:0.00} s a run{From:l}",
            emote.Id,
            race,
            found.Opening,
            found.Seconds,
            main is null ? ", its file not being found" : string.Empty
        );
        return known[emote.Id] = found;
    }

    private double? Read(ushort timeline)
    {
        if (timeline == 0)
            return null;
        var key = Plugin.Data.GetExcelSheet<ActionTimeline>().GetRow(timeline).Key.ExtractText();
        // Women's codes have even hundreds.
        foreach (var from in new[] { race, race / 100 % 2 == 0 ? Woman : Man, Man })
        {
            var path = $"chara/human/c{from:D4}/animation/a0001/bt_common/{key}.pap";
            if (Plugin.Data.GetFile(path) is { } file && AnimationFile.Seconds(file.Data) is { } seconds)
                return seconds;
        }

        return null;
    }
}
#endif
