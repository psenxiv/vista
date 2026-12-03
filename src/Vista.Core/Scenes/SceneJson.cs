using System.Text.Json.Serialization;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Effects;
using Vista.Core.Tracks.Playback;
using Vista.Core.Tracks.Timing;
using static Vista.Core.Scenes.FileJson;

namespace Vista.Core.Scenes;

/// <summary>Reads and writes scene and preset files.</summary>
public static class SceneJson
{
    /// <summary>The first scene file format, which a settings record with no scenes entry counts as.</summary>
    public const int FirstSceneFormat = 1;

    /// <summary>The scene file format that added the switchboard; it holds no choreographies.</summary>
    public const int SwitchboardSceneFormat = 2;

    /// <summary>The scene file format this version writes; it reads this one and every earlier one.</summary>
    public const int SceneFormat = 3;

    /// <summary>The preset file format this version writes and the only one it reads.</summary>
    public const int PresetFormat = 1;

    /// <summary>The scene as indented JSON.</summary>
    public static string Write(Scene scene) =>
        FileJson.Write(
            new SceneFile(
                SceneFormat,
                FromAnchor(scene.Anchor),
                scene.AnchorPlaced,
                scene.SelectedPlaylistId,
                scene.Hidden.Order().ToList(),
                scene
                    .Playlists.Select(p => new PlaylistDto(
                        p.Id,
                        p.Name,
                        p.Loops,
                        p.Entries.Select(e => new EntryDto(e.Id, e.TrackId, e.Loops, e.Transition)).ToList()
                    ))
                    .ToList(),
                scene.Tracks.Select(t => FromTrack(t, identity: true)).ToList(),
                FromSwitchboard(scene.Switchboard),
                scene.SelectedChoreographyId,
                ChoreographyJson.ToDtos(scene.Choreographies)
            )
        );

    /// <summary>The scene in <paramref name="json"/>, from this format or an earlier one; throws NewerFormatException for a later format and InvalidDataException when it is malformed.</summary>
    public static Scene Read(string json) =>
        FormatOf(json) switch
        {
            FirstSceneFormat => FromV1(Parse<SceneFileV1>(json, FirstSceneFormat)),
            SwitchboardSceneFormat => FromV2(Parse<SceneFileV2>(json, SwitchboardSceneFormat)),
            SceneFormat => FromFile(Parse<SceneFile>(json, SceneFormat)),
            > SceneFormat => throw new NewerFormatException(),
            var other => throw new InvalidDataException($"There is no scene format {other}."),
        };

    /// <summary>The format number of the scene or preset file in <paramref name="json"/>; throws InvalidDataException when it has none.</summary>
    public static int FormatOf(string json) => FileJson.FormatOf(json);

    /// <summary>The preset as indented JSON, without the track's id, name or anchor.</summary>
    public static string WritePreset(Preset preset) =>
        FileJson.Write(new PresetFile(PresetFormat, preset.Yaw, FromTrack(preset.Track, identity: false)));

    /// <summary>The preset in <paramref name="json"/>, its track with a new id, an empty name and no anchor; throws InvalidDataException when it is malformed or another format.</summary>
    public static Preset ReadPreset(string json)
    {
        var file = Parse<PresetFile>(json, PresetFormat);
        if (!float.IsFinite(file.Yaw))
            throw new InvalidDataException("The preset's yaw is out of range.");
        return new Preset(Checked(ToTrack(file.Track, identity: false)), file.Yaw);
    }

    private static Scene FromFile(SceneFile file)
    {
        var (choreographies, selected) = ChoreographyJson.Read(file.Choreographies, file.SelectedChoreography);
        return FromV2(file.AsV2()) with { Choreographies = choreographies, SelectedChoreographyId = selected };
    }

    private static Scene FromV2(SceneFileV2 file)
    {
        var tracks = ReadTracks(file.Tracks);
        var playlists = Each(file.Playlists, p => new Playlist(p.Id, p.Name, ReadEntries(p.Entries, tracks), p.Loops));
        if (playlists.Count == 0)
            throw new InvalidDataException("A scene needs a playlist.");
        if (playlists.Select(p => p.Id).Distinct().Count() != playlists.Count)
            throw new InvalidDataException("Two playlists share an id.");
        var selected = playlists.Any(p => p.Id == file.SelectedPlaylist) ? file.SelectedPlaylist : playlists[0].Id;
        return new Scene(
            tracks,
            file.Hidden.ToHashSet(),
            playlists,
            selected,
            file.Switchboard is { } board ? ReadSwitchboard(board, tracks, playlists) : SwitchboardEditing.Empty(),
            CheckedAnchor(file.Anchor),
            file.AnchorPlaced
        );
    }

    private static Scene FromV1(SceneFileV1 file)
    {
        var tracks = ReadTracks(file.Tracks);
        var playlist = new Playlist(
            Guid.NewGuid(),
            PlaylistEditing.FirstName,
            ReadEntries(file.Playlist, tracks),
            file.PlaylistLoops
        );
        return new Scene(
            tracks,
            file.Hidden.ToHashSet(),
            [playlist],
            playlist.Id,
            SwitchboardEditing.Empty(),
            CheckedAnchor(file.Anchor),
            file.AnchorPlaced
        );
    }

    private static List<Track> ReadTracks(IReadOnlyList<TrackDto?> items)
    {
        var tracks = Each(items, t => Checked(ToTrack(t, identity: true)));
        if (tracks.Count == 0)
            throw new InvalidDataException("A scene needs a track.");
        if (tracks.Select(t => t.Id).Distinct().Count() != tracks.Count)
            throw new InvalidDataException("Two tracks share an id.");
        return tracks;
    }

    private static List<PlaylistEntry> ReadEntries(IReadOnlyList<EntryDto?> items, IReadOnlyList<Track> tracks)
    {
        if (items.Any(e => e is not null && !tracks.Any(t => t.Id == e.TrackId)))
            throw new InvalidDataException("A playlist entry names a missing track.");
        if (items.Any(e => e?.Loops is { } n && (n < 1 || n > PlaylistEditing.MaxLoops)))
            throw new InvalidDataException("A playlist entry's repeats are out of range.");
        return Each(items, e => new PlaylistEntry(e.Id, e.TrackId, e.Loops, e.Transition));
    }

    /// <summary>The switchboard in a file: a Program or Next off the slots or on an empty one reads as none, as does a resume point on an empty slot; any other malformed value throws InvalidDataException.</summary>
    private static Switchboard ReadSwitchboard(
        SwitchboardDto board,
        IReadOnlyList<Track> tracks,
        IReadOnlyList<Playlist> playlists
    )
    {
        if (board.Slots.Count != SwitchboardEditing.SlotCount)
            throw new InvalidDataException($"The switchboard needs {SwitchboardEditing.SlotCount} slots.");
        var slots = board.Slots.Select(s => s is null ? null : ReadSlot(s, tracks, playlists)).ToArray();

        var live = board.Live;
        if (live.Resume.Count != SwitchboardEditing.SlotCount)
            throw new InvalidDataException($"The switchboard needs {SwitchboardEditing.SlotCount} resume points.");
        if (live.ProgramTime < 0.0 || live.Resume.Any(r => r < 0.0))
            throw new InvalidDataException("A switchboard time is negative.");
        int? OnSlot(int? slot) =>
            slot is >= 0 and < SwitchboardEditing.SlotCount && slots[slot.Value] is not null ? slot : null;
        var program = OnSlot(live.Program);
        return new Switchboard(
            slots,
            board.DirectCut,
            board.KeepRolling,
            board.AutoNext,
            new OnAir(
                program,
                OnSlot(live.Next),
                program is null ? 0.0 : live.ProgramTime,
                live.Resume.Select((r, i) => slots[i] is null ? null : r).ToArray()
            ),
            board.Enabled
        );
    }

    /// <summary>A slot in a file, which must name exactly one of the scene's tracks or playlists; its name, if it has one, is its own and must be one a track could have.</summary>
    private static Slot ReadSlot(SlotDto slot, IReadOnlyList<Track> tracks, IReadOnlyList<Playlist> playlists)
    {
        if (slot.Name is not null && SceneNames.LengthRefusal(slot.Name) is not null)
            throw new InvalidDataException("A switchboard slot's name is blank or too long.");
        var known = (slot.TrackId, slot.PlaylistId) switch
        {
            ({ } track, null) => tracks.Any(t => t.Id == track),
            (null, { } playlist) => playlists.Any(p => p.Id == playlist),
            _ => throw new InvalidDataException("A switchboard slot needs one track or playlist."),
        };
        return known
            ? new Slot(slot.Name?.Trim(), slot.TrackId, slot.PlaylistId)
            : throw new InvalidDataException("A switchboard slot names a missing track or playlist.");
    }

    private static SwitchboardDto FromSwitchboard(Switchboard board) =>
        new(
            board.Slots.Select(s => s is null ? null : new SlotDto(s.TrackId, s.PlaylistId, s.Name)).ToList(),
            board.DirectCut,
            board.KeepRolling,
            board.AutoNext,
            new OnAirDto(board.Live.Program, board.Live.Next, board.Live.ProgramTime, board.Live.Resume),
            board.Enabled
        );

    private static Anchor CheckedAnchor(AnchorDto anchor) =>
        Finite(anchor.Position) && float.IsFinite(anchor.Yaw)
            ? ToAnchor(anchor)
            : throw new InvalidDataException("The scene anchor is out of range.");

    private static TrackDto FromTrack(Track t, bool identity) =>
        new(
            t.Speed,
            t.Aim,
            t.Direction,
            t.Loop,
            FromVector(t.LookAt),
            t.LookAtPlaced,
            t.TargetName,
            t.TargetWorld,
            t.AimHeight,
            t.Smoothing,
            t.FollowTurns,
            t.FollowLooks,
            t.Points.Select(p => new PointDto(FromVector(p.Position), p.Yaw, p.Pitch, p.Fov, p.Roll)).ToList(),
            t.Timing.Select(k => new TimingDto(
                    k.LegSpeed,
                    k.Hold,
                    k.InMode,
                    k.OutMode,
                    k.InTangent,
                    k.OutTangent,
                    k.Broken,
                    k.Effects.Handheld > 0f ? k.Effects.Handheld : null,
                    k.Effects.Shake > 0f ? k.Effects.Shake : null,
                    k.Effects.Walk > 0f ? k.Effects.Walk : null,
                    k.Effects.Pace != CameraEffects.DefaultPace ? k.Effects.Pace : null
                ))
                .ToList(),
            identity ? t.Id : null,
            identity ? t.Name : null,
            identity ? FromAnchor(t.Anchor) : null,
            identity ? t.AnchorPlaced : null,
            t.LookAhead
        );

    private static Track ToTrack(TrackDto t, bool identity)
    {
        var points = Each(t.Points, p => new ControlPoint(ToVector(p.Position), p.Yaw, p.Pitch, p.Fov, p.Roll));
        var timing = Each(
            t.Timing,
            k => new PointTiming(k.LegSpeed, k.Hold, k.InMode, k.OutMode, k.InTangent, k.OutTangent, k.Broken)
            {
                Effects = new CameraEffects(
                    k.Handheld ?? 0f,
                    k.Shake ?? 0f,
                    k.Walk ?? 0f,
                    k.Pace ?? CameraEffects.DefaultPace
                ),
            }
        );
        if (points.Count != timing.Count)
            throw new InvalidDataException("A track's points and timing differ in count.");

        var track = new Track(
            Guid.NewGuid(),
            string.Empty,
            points,
            timing,
            t.Speed,
            t.Aim,
            t.Direction,
            t.Loop,
            LookAt: ToVector(t.LookAt),
            LookAtPlaced: t.LookAtPlaced,
            TargetName: t.TargetName,
            TargetWorld: t.TargetWorld,
            AimHeight: t.AimHeight,
            Smoothing: t.Smoothing,
            FollowTurns: t.FollowTurns,
            FollowLooks: t.FollowLooks,
            LookAhead: t.LookAhead
        );
        if (!identity)
            return track;

        if (
            t.Id is not { } id
            || t.Name is not { } name
            || t.Anchor is not { } anchor
            || t.AnchorPlaced is not { } placed
        )
            throw new InvalidDataException("A scene track needs an id, name and anchor.");
        return track with { Id = id, Name = name, Anchor = ToAnchor(anchor), AnchorPlaced = placed };
    }

    /// <summary>The track when every value is within the editor's limits and it can be played; throws InvalidDataException otherwise.</summary>
    private static Track Checked(Track t)
    {
        // Written so NaN fails every check.
        static bool In(float v, float low, float high) => v >= low && v <= high;

        var fits =
            In(t.Speed, TrackEditing.MinSpeed, TrackEditing.MaxSpeed)
            && In(t.AimHeight, 0f, TrackEditing.MaxAimHeight)
            && In(t.Smoothing, 0f, 1f)
            && In(t.LookAhead, 0f, TrackEditing.MaxLookAhead)
            && Vectors.IsFinite(t.LookAt)
            && Vectors.IsFinite(t.Anchor.Position)
            && float.IsFinite(t.Anchor.Yaw)
            // A point records the camera as it was, which the editor's pitch and FoV limits don't bound, so only the impossible is refused.
            && t.Points.All(p =>
                Vectors.IsFinite(p.Position)
                && float.IsFinite(p.Yaw)
                && In(p.Pitch, -MathF.PI / 2f, MathF.PI / 2f)
                && p.Fov > 0f
                && p.Fov < MathF.PI
                && float.IsFinite(p.Roll)
            )
            && t.Timing.All(k =>
                (k.LegSpeed is not { } s || In(s, TrackEditing.MinSpeed, TrackEditing.MaxSpeed))
                && In(k.Hold, 0f, TrackEditing.MaxSeconds)
                && float.IsFinite(k.InTangent)
                && float.IsFinite(k.OutTangent)
                && In(k.Effects.Handheld, 0f, 1f)
                && In(k.Effects.Shake, 0f, 1f)
                && In(k.Effects.Walk, 0f, 1f)
                && In(k.Effects.Pace, CameraEffects.MinPace, CameraEffects.MaxPace)
            );
        if (!fits)
            throw new InvalidDataException("A track has a value out of range.");

        try
        {
            _ = new TrackEvaluator(t);
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException($"A track can't be played: {e.Message}", e);
        }

        return t;
    }

    private static bool Finite(VectorDto v) => Vectors.IsFinite(ToVector(v));

    private static AnchorDto FromAnchor(Anchor a) => new(FromVector(a.Position), a.Yaw);

    private static Anchor ToAnchor(AnchorDto a) => new(ToVector(a.Position), a.Yaw);

    private sealed record SceneFile(
        int Format,
        AnchorDto Anchor,
        bool AnchorPlaced,
        Guid SelectedPlaylist,
        IReadOnlyList<Guid> Hidden,
        IReadOnlyList<PlaylistDto?> Playlists,
        IReadOnlyList<TrackDto?> Tracks,
        SwitchboardDto? Switchboard,
        Guid SelectedChoreography,
        IReadOnlyList<ChoreographyJson.ChoreographyDto?> Choreographies
    )
    {
        public SceneFileV2 AsV2() =>
            new(Format, Anchor, AnchorPlaced, SelectedPlaylist, Hidden, Playlists, Tracks, Switchboard);
    }

    /// <summary>A scene file in format 2, which held no choreographies; frozen, as files in it are still read.</summary>
    private sealed record SceneFileV2(
        int Format,
        AnchorDto Anchor,
        bool AnchorPlaced,
        Guid SelectedPlaylist,
        IReadOnlyList<Guid> Hidden,
        IReadOnlyList<PlaylistDto?> Playlists,
        IReadOnlyList<TrackDto?> Tracks,
        SwitchboardDto? Switchboard = null
    );

    private sealed record SwitchboardDto(
        IReadOnlyList<SlotDto?> Slots,
        bool DirectCut,
        bool KeepRolling,
        bool AutoNext,
        OnAirDto Live,
        bool Enabled = false
    );

    private sealed record SlotDto(Guid? TrackId, Guid? PlaylistId, string? Name = null);

    private sealed record OnAirDto(int? Program, int? Next, double ProgramTime, IReadOnlyList<double?> Resume);

    /// <summary>A scene file in format 1, which held one playlist; frozen, as files in it are still read.</summary>
    private sealed record SceneFileV1(
        int Format,
        AnchorDto Anchor,
        bool AnchorPlaced,
        bool PlaylistLoops,
        IReadOnlyList<Guid> Hidden,
        IReadOnlyList<EntryDto?> Playlist,
        IReadOnlyList<TrackDto?> Tracks
    );

    private sealed record PlaylistDto(Guid Id, string Name, bool Loops, IReadOnlyList<EntryDto?> Entries);

    private sealed record PresetFile(int Format, float Yaw, TrackDto Track);

    private sealed record TrackDto(
        float Speed,
        AimMode Aim,
        PlaybackDirection Direction,
        bool Loop,
        VectorDto LookAt,
        bool LookAtPlaced,
        string? TargetName,
        string? TargetWorld,
        float AimHeight,
        float Smoothing,
        bool FollowTurns,
        bool FollowLooks,
        IReadOnlyList<PointDto?> Points,
        IReadOnlyList<TimingDto?> Timing,
        [property: JsonPropertyOrder(-1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? Id = null,
        [property: JsonPropertyOrder(-1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            string? Name = null,
        [property: JsonPropertyOrder(-1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            AnchorDto? Anchor = null,
        [property: JsonPropertyOrder(-1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            bool? AnchorPlaced = null,
        float LookAhead = TrackEditing.DefaultLookAhead
    );

    private sealed record PointDto(VectorDto Position, float Yaw, float Pitch, float Fov, float Roll);

    private sealed record TimingDto(
        float? LegSpeed,
        float Hold,
        TangentMode InMode,
        TangentMode OutMode,
        float InTangent,
        float OutTangent,
        bool Broken,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Handheld = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Shake = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Walk = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Pace = null
    );

    private sealed record EntryDto(Guid Id, Guid TrackId, int? Loops, Transition Transition);

    private sealed record AnchorDto(VectorDto Position, float Yaw);
}
