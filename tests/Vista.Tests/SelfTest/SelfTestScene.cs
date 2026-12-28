#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Tests.Choreography;
using Vista.Tests.Regression;

namespace Vista.Tests.SelfTest;

/// <summary>The self-test's scene: two actors' timeline, two shots that track the lead, the camera regression cases above them with an empty timeline, and its committed file.</summary>
internal static class SelfTestScene
{
    /// <summary>The scene file's name, which is also the scene's name in Vista's scene list.</summary>
    internal const string FileName = $"{SelfTestChecks.SceneName}.json";

    /// <summary>Stands in for the lead until one is chosen; no player has this name or world 0.</summary>
    internal static readonly ActorCharacter Lead = new("Self-test Lead", 0, CharacterKind.Player, 0, 201);

    /// <summary>Stands in for the partner until one is chosen.</summary>
    internal static readonly ActorCharacter Partner = new("Self-test Partner", 0, CharacterKind.Player, 0, 202);

    private const float WatchSeconds = 9.5f;
    private const float FollowSeconds = 8.5f;

    /// <summary>The scene as the builder makes it, with its anchor at the origin and fixed ids so its file only changes when its content does.</summary>
    internal static Scene Build()
    {
        Track[] shots = [Watching(), Following()];
        var entries = shots.Select((t, i) => new PlaylistEntry(Id(2, i), t.Id)).ToArray();
        var playlist = new Playlist(Id(3, 0), PlaylistEditing.FirstName, entries);
        var cases = new Playlist(SelfTestChecks.RegressionPlaylist, "Camera cases", RegressionScene.Entries());
        var timeline = new SceneChoreography(
            Id(4, 0),
            ChoreographyEditing.FirstName,
            playlist.Id,
            [
                new ActorEntry(SelfTestChecks.LeadRow, Lead, LeadActor()),
                new ActorEntry(SelfTestChecks.PartnerRow, Partner, PartnerActor()),
            ]
        );
        var empty = new SceneChoreography(SelfTestChecks.RegressionTimeline, "Camera cases", cases.Id, []);
        return new Scene(
            [.. shots, .. RegressionScene.Tracks(Vector3.UnitY * SelfTestChecks.RegressionHeight)],
            new HashSet<Guid>(),
            [playlist, cases],
            playlist.Id,
            SwitchboardEditing.Empty(),
            Anchor.Origin,
            AnchorPlaced: true
        )
        {
            Choreographies = [timeline, empty],
            SelectedChoreographyId = timeline.Id,
        };
    }

    /// <summary>The committed scene file's path in the repository.</summary>
    internal static string FilePath() => Path.Combine(Fixtures.RepositoryRoot(), "tests", "scenes", FileName);

    /// <summary>The scene as its committed file holds it.</summary>
    internal static Scene Read() => SceneJson.Read(File.ReadAllText(FilePath()));

    /// <summary>The committed scene with the camera regression cases selected, as the run selects them.</summary>
    internal static Scene ReadOnCases() => ChoreographyEditing.Select(Read(), SelfTestChecks.RegressionTimeline);

    /// <summary>The Watch Target and Follow Target shots' tracks in <paramref name="scene"/>.</summary>
    internal static IReadOnlyList<Track> Shots(Scene scene) =>
        [SceneEditing.Get(scene, SelfTestChecks.WatchTrack), SceneEditing.Get(scene, SelfTestChecks.FollowTrack)];

    /// <summary>The rows the Timeline has once <paramref name="scene"/> is open.</summary>
    internal static ActorRows Restored(Scene scene)
    {
        var rows = new ActorRows();
        rows.Restore(
            new ChoreographySnapshot(ChoreographyPlaces.Entries(scene), null, null),
            ChoreographyFixtures.RunsOf
        );
        return rows;
    }

    /// <summary>Both rows' schedules, their targets placed as the Timeline places them.</summary>
    internal static (ActorSchedule Lead, ActorSchedule Partner) Rows(Scene scene)
    {
        var rows = Restored(scene);
        return (rows.Find(SelfTestChecks.LeadRow)!.Schedule, rows.Find(SelfTestChecks.PartnerRow)!.Schedule);
    }

    /// <summary>A fixed id: the kind (2 a playlist entry, 3 a playlist, 4 a timeline) and its index.</summary>
    private static Guid Id(int kind, int index) => new($"5e1f7e57-0000-0000-{kind:D4}-{index:D12}");

    /// <summary>Walks 5 yalms, waves, runs 6.3 yalms and sits; looks at the partner once the wave is over, so the wave isn't aimed at them.</summary>
    private static Actor LeadActor()
    {
        var actor = new Actor(SelfTestChecks.LeadStart, 0f, []) { Label = "Lead" };
        actor = AddAt(actor, 1.0, new MoveAction(null, SelfTestChecks.LeadMarks[0], Gait.Walk));
        actor = AddAt(actor, 4.5, Wave());
        actor = AddAt(actor, 10.0, new MoveAction(null, SelfTestChecks.LeadMarks[1], Gait.Run));
        actor = FlagEditing.AddTarget(actor, 9.0, new TargetRow(SelfTestChecks.PartnerRow)).Actor;
        actor = FlagEditing.AddExpression(actor, 9.5, ChoreographyFixtures.Smile).Actor;
        return FlagEditing.AddSitting(actor, 12.0, SelfTestChecks.LeadSeat).Actor;
    }

    /// <summary>Waves beside the lead's start, then looks at the lead.</summary>
    private static Actor PartnerActor()
    {
        var actor = new Actor(SelfTestChecks.PartnerStart, 0f, []) { Label = "Partner" };
        actor = AddAt(actor, 2.0, Wave());
        return FlagEditing.AddTarget(actor, 7.0, new TargetRow(SelfTestChecks.LeadRow)).Actor;
    }

    private static EmoteAction Wave() => new(null, ChoreographyFixtures.Wave, new EmoteLength.Seconds(4.0));

    /// <summary>Adds <paramref name="action"/> and drags it to <paramref name="start"/>, as the Timeline does, so it has a start of its own.</summary>
    private static Actor AddAt(Actor actor, double start, ActorAction action)
    {
        var (added, index) = ActionEditing.Add(Laid(actor), action);
        var schedule = Laid(added);
        return ActionEditing.Drag(schedule, index, start - schedule.Blocks[index].Start, rest: false, snap: 0.0);
    }

    private static ActorSchedule Laid(Actor actor) => new(actor, ChoreographyFixtures.Runs);

    /// <summary>Watches the lead while moving along the far side of their walk from the partner.</summary>
    private static Track Watching()
    {
        // The recorded aim looks at the anchor's aim point, 0.7 below: yaw π − atan(2/6) and 3π/4, pitch −atan(0.7/√40) and −atan(0.7/√32).
        var track = Fixtures.TrackThrough(
            [
                new ControlPoint(new Vector3(2f, 2f, -6f), 2.8198f, -0.1102f, PathShapes.Fov),
                new ControlPoint(new Vector3(4f, 2f, -4f), 2.3562f, -0.1231f, PathShapes.Fov),
            ],
            AimMode.WatchTarget
        );
        return Shot(TrackEditing.SetLegDuration(track, 1, WatchSeconds), SelfTestChecks.WatchTrack, "Watch the lead");
    }

    /// <summary>Follows 3 yalms behind the lead and 2 up, looking at them.</summary>
    private static Track Following()
    {
        // Pitch −atan(0.7/3).
        var track = Fixtures.TrackThrough(
            [new ControlPoint(new Vector3(0f, 2f, 3f), 0f, -0.2292f, PathShapes.Fov)],
            AimMode.FollowTarget
        );
        return Shot(TrackEditing.SetHold(track, 0, FollowSeconds), SelfTestChecks.FollowTrack, "Follow the lead");
    }

    /// <summary><paramref name="track"/> on the lead with no smoothing, at the shots' anchor.</summary>
    private static Track Shot(Track track, Guid id, string name) =>
        TrackEditing.SetSmoothing(TrackEditing.SetTarget(track, Lead.Name, null), 0f) with
        {
            Id = id,
            Name = name,
            Anchor = new Anchor(SelfTestChecks.ShotAnchor, 0f),
            AnchorPlaced = true,
        };
}
#endif
