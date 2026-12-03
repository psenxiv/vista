using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using Lumina.Excel.Sheets;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>How long one run of an emote takes one actor: from the game's animation files for their race and sex, until it's seen to be something else.</summary>
internal sealed class EmoteLengths
{
    /// <summary>One run of an emote whose file isn't found, in seconds.</summary>
    private const double Unknown = 3.0;

    /// <summary>How far, in seconds, a length seen must be from the one used to be used instead.</summary>
    private const double Different = 0.05;

    private readonly int race;
    private readonly EmoteCatalogue emotes;

    // What the files say for each race and emote, which never changes.
    private static readonly Dictionary<(int Race, EmoteVersion Version), EmoteRun> Files = [];

    // What was seen instead of it.
    private readonly Dictionary<EmoteVersion, SeenRun> seen = [];

    /// <summary>The lengths for a race, or a Midlander man's when it isn't known.</summary>
    public EmoteLengths(int race, EmoteCatalogue emotes)
    {
        this.race = race == 0 ? AnimationFile.MidlanderMan : race;
        this.emotes = emotes;
    }

    /// <summary>The race and sex they're for, as the game numbers them.</summary>
    public int Race => race;

    /// <summary>True when a length was seen that the last <see cref="Runs"/> doesn't have.</summary>
    public bool Changed { get; private set; }

    /// <summary>The lengths for the race of <paramref name="actor"/>, or a Midlander man's when it has none.</summary>
    public static unsafe EmoteLengths For(GposeCharacter actor, EmoteCatalogue emotes)
    {
        if (!GposeCharacters.TryFind(actor, out var character, out _, anyMode: true))
            return new EmoteLengths(AnimationFile.MidlanderMan, emotes);
        var drawn = character->DrawObject;
        var human =
            drawn->Object.GetObjectType() == ObjectType.CharacterBase
            && ((CharacterBase*)drawn)->GetModelType() == CharacterBase.ModelType.Human;
        return new EmoteLengths(human ? ((Human*)drawn)->RaceSexId : AnimationFile.MidlanderMan, emotes);
    }

    /// <summary>The lengths as they are now, which what's seen later doesn't change.</summary>
    public Func<EmoteVersion, EmoteRun> Runs()
    {
        Changed = false;
        var now = new Dictionary<EmoteVersion, SeenRun>(seen);
        return version => Of(version, now);
    }

    /// <summary>Uses the length of an emote's opening or main animation as seen on the actor, when it's another than the one used.</summary>
    public void Saw(EmoteMeasure measure)
    {
        var version = new EmoteVersion(measure.Emote, measure.Aimed);
        var used = Of(version, seen);
        var before = measure.Opening ? used.Opening : used.Seconds;
        if (Math.Abs(measure.Seconds - before) <= Different)
            return;
        var known = seen.GetValueOrDefault(version);
        seen[version] = measure.Opening
            ? known with
            {
                Opening = measure.Seconds,
            }
            : known with
            {
                Seconds = measure.Seconds,
            };
        Changed = true;
        Plugin.Log.Information(
            "[actors] emote {Emote}'s {Version:l} {Part:l} is {Seconds:0.00} s long, not {Before:0.00} s",
            measure.Emote,
            measure.Aimed ? "aimed" : "unaimed",
            measure.Opening ? "opening" : "main animation",
            measure.Seconds,
            before
        );
    }

    /// <summary>How long a version of an emote takes, with what was <paramref name="seen"/> in the place of what its files say.</summary>
    private EmoteRun Of(EmoteVersion version, Dictionary<EmoteVersion, SeenRun> seen)
    {
        if (emotes.Find(version.Emote) is not { } emote)
            return default;
        var file = File(emote, version);
        var (opening, seconds) = seen.GetValueOrDefault(version);
        return new EmoteRun(opening ?? file.Opening, seconds ?? file.Seconds);
    }

    /// <summary>How long an emote's files say it takes.</summary>
    private EmoteRun File(GameEmote emote, EmoteVersion version)
    {
        if (Files.TryGetValue((race, version), out var run))
            return run;
        var main = Read(emote.Version(version.Aimed).Main);
        var found = new EmoteRun(Read(emote.Intro) ?? 0.0, main ?? Unknown);
        Plugin.Log.Information(
            "[actors] emote {Emote} {Version:l} takes race {Race} {Opening:0.00} s and then {Seconds:0.00} s a run{From:l}",
            emote.Id,
            version.Aimed ? "aimed" : "unaimed",
            race,
            found.Opening,
            found.Seconds,
            main is null ? ", its file not being found" : string.Empty
        );
        return Files[(race, version)] = found;
    }

    private double? Read(ushort timeline)
    {
        if (timeline == 0)
            return null;
        var key = Plugin.Data.GetExcelSheet<ActionTimeline>().GetRow(timeline).Key.ExtractText();
        foreach (var path in AnimationFile.Paths(race, key))
        {
            if (Plugin.Data.GetFile(path) is { } file && AnimationFile.Seconds(file.Data) is { } seconds)
                return seconds;
        }

        return null;
    }

    /// <summary>What was seen of an emote; null where nothing was.</summary>
    private readonly record struct SeenRun(double? Opening, double? Seconds);
}
