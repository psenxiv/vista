using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Tests.Choreography;

namespace Vista.Tests.SelfTest;

/// <summary>The self-test's scene: two actors' timeline and two shots that track the lead, and its committed file.</summary>
internal static class SelfTestScene
{
    /// <summary>The scene file's name, which is also the scene's name in Vista's scene list.</summary>
    internal const string FileName = "Vista - Self Test.json";

    /// <summary>The environment variable that makes the file test rewrite the file instead of checking it.</summary>
    internal const string WriteVariable = "VISTA_WRITE_SELF_TEST_SCENE";

    /// <summary>The lead's row on the timeline.</summary>
    internal const int LeadRow = 1;

    /// <summary>The partner's row on the timeline.</summary>
    internal const int PartnerRow = 2;

    /// <summary>The Watch Target shot's track.</summary>
    internal static readonly Guid WatchTrack = Id(1, 0);

    /// <summary>The Follow Target shot's track.</summary>
    internal static readonly Guid FollowTrack = Id(1, 1);

    /// <summary>Stands in for the lead until one is chosen; no player has this name or world 0.</summary>
    internal static readonly ActorCharacter Lead = new("Self-test Lead", 0, CharacterKind.Player, 0, 201);

    /// <summary>Stands in for the partner until one is chosen.</summary>
    internal static readonly ActorCharacter Partner = new("Self-test Partner", 0, CharacterKind.Player, 0, 202);

    /// <summary>Both shots' anchor, from the scene's: the middle of the lead's path, so the lead is always nearer it than the partner.</summary>
    private static readonly Vector3 ShotAnchor = new(1f, 0f, 3f);

    private const float WatchSeconds = 9.5f;
    private const float FollowSeconds = 8.5f;

    /// <summary>The scene as the builder makes it, with its anchor at the origin and fixed ids so its file only changes when its content does.</summary>
    internal static Scene Build()
    {
        Track[] tracks = [Watching(), Following()];
        var entries = tracks.Select((t, i) => new PlaylistEntry(Id(2, i), t.Id)).ToArray();
        var playlist = new Playlist(Id(3, 0), PlaylistEditing.FirstName, entries);
        var timeline = new SceneChoreography(
            Id(4, 0),
            ChoreographyEditing.FirstName,
            playlist.Id,
            [new ActorEntry(LeadRow, Lead, LeadActor()), new ActorEntry(PartnerRow, Partner, PartnerActor())]
        );
        return new Scene(
            tracks,
            new HashSet<Guid>(),
            [playlist],
            playlist.Id,
            SwitchboardEditing.Empty(),
            Anchor.Origin,
            AnchorPlaced: true
        )
        {
            Choreographies = [timeline],
            SelectedChoreographyId = timeline.Id,
        };
    }

    /// <summary>The committed scene file's path in the repository.</summary>
    internal static string FilePath() => Path.Combine(Fixtures.RepositoryRoot(), "tests", "scenes", FileName);

    /// <summary>A fixed id: the kind (1 a track, 2 a playlist entry, 3 a playlist, 4 a timeline) and its index.</summary>
    private static Guid Id(int kind, int index) => new($"5e1f7e57-0000-0000-{kind:D4}-{index:D12}");

    /// <summary>Walks 5 yalms, waves, runs 6.3 yalms and sits; looks at the partner once the wave is over, so the wave isn't aimed at them.</summary>
    private static Actor LeadActor()
    {
        var actor = new Actor(Vector3.Zero, 0f, []) { Label = "Lead" };
        actor = AddAt(actor, 1.0, new MoveAction(null, new Vector3(4f, 0f, 3f), Gait.Walk));
        actor = AddAt(actor, 4.5, Wave());
        actor = AddAt(actor, 10.0, new MoveAction(null, new Vector3(-2.3f, 0f, 3f), Gait.Run));
        actor = FlagEditing.AddTarget(actor, 9.0, new TargetRow(PartnerRow)).Actor;
        actor = FlagEditing.AddExpression(actor, 9.5, ChoreographyFixtures.Smile).Actor;
        return FlagEditing.AddSitting(actor, 12.0, ChoreographyFixtures.OnChair with { Height = 0.3f }).Actor;
    }

    /// <summary>Waves beside the lead's start, then looks at the lead.</summary>
    private static Actor PartnerActor()
    {
        var actor = new Actor(new Vector3(-3f, 0f, 0f), 0f, []) { Label = "Partner" };
        actor = AddAt(actor, 2.0, Wave());
        return FlagEditing.AddTarget(actor, 7.0, new TargetRow(LeadRow)).Actor;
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
        return Shot(TrackEditing.SetLegDuration(track, 1, WatchSeconds), WatchTrack, "Watch the lead");
    }

    /// <summary>Follows 3 yalms behind the lead and 2 up, looking at them.</summary>
    private static Track Following()
    {
        // Pitch −atan(0.7/3).
        var track = Fixtures.TrackThrough(
            [new ControlPoint(new Vector3(0f, 2f, 3f), 0f, -0.2292f, PathShapes.Fov)],
            AimMode.FollowTarget
        );
        return Shot(TrackEditing.SetHold(track, 0, FollowSeconds), FollowTrack, "Follow the lead");
    }

    /// <summary><paramref name="track"/> on the lead with no smoothing, at the shots' anchor.</summary>
    private static Track Shot(Track track, Guid id, string name) =>
        TrackEditing.SetSmoothing(TrackEditing.SetTarget(track, Lead.Name, null), 0f) with
        {
            Id = id,
            Name = name,
            Anchor = new Anchor(ShotAnchor, 0f),
            AnchorPlaced = true,
        };
}
