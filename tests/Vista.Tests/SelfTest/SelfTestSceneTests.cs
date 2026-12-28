#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.SelfTest;

public class SelfTestSceneTests
{
    /// <summary>The longest the run of the timeline and of the playlist may be, in seconds.</summary>
    private const double LongestSeconds = 60.0;

    /// <summary>How far from the scene's anchor anything in it may be, in yalms.</summary>
    private const float LayoutReach = 6f;

    /// <summary>Seconds between the times sampled.</summary>
    private const double Step = 0.05;

    [Fact]
    public void TheSceneFileIsCurrent()
    {
        var built = SceneJson.Write(SelfTestScene.Build());
        var path = SelfTestScene.FilePath();
        if (Environment.GetEnvironmentVariable(SelfTestScene.WriteVariable) == "1")
        {
            File.WriteAllText(path, built);
            return;
        }

        // Git may check the file out with either line ending.
        var committed = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";
        Assert.True(committed == built.ReplaceLineEndings("\n"), "Run `make self-test-scene`");
    }

    [Fact]
    public void TheRowsAreLabelledAndGivenToCharactersWhoCantExist()
    {
        var actors = Assert.Single(Read().Choreographies).Actors;

        Assert.Equal([SelfTestChecks.LeadRow, SelfTestChecks.PartnerRow], actors.Select(a => a.Id));
        Assert.Equal(["Lead", "Partner"], actors.Select(a => a.Actor.Label));
        Assert.Equal(["Self-test Lead", "Self-test Partner"], actors.Select(a => a.Who.Name));
        Assert.All(actors, a => Assert.Equal((0, CharacterKind.Player), (a.Who.World, a.Who.Kind)));
    }

    [Fact]
    public void TheLeadWalksWavesRunsAndSitsAtFixedTimes()
    {
        var lead = Rows(Read()).Lead;

        StartsAre(lead.Actor, 1.0, 4.5, 10.0);
        // 5 yalms at a walk's 2 a second.
        BlockIs(lead, 0, 1.0, 3.5);
        BlockIs(lead, 1, 4.5, 8.5);
        // 6.3 yalms at a run's 6.3 a second.
        BlockIs(lead, 2, 10.0, 11.0);
        Assert.Equal(
            [Activity.Walking, Activity.Emoting, Activity.Running],
            new[] { 2.0, 6.0, 10.5 }.Select(t => lead.At(t).Activity)
        );
        var sitting = Assert.Single(lead.Actor.Sitting.Points);
        Assert.Equal((12.0, new ActorSitting(SeatKind.Chair, Height: 0.3f)), (sitting.Time, sitting.Value));
    }

    [Fact]
    public void EachActorLooksAtTheOthersRowOnlyOnceTheirOwnWaveIsOver()
    {
        var (lead, partner) = Rows(Read());

        StartsAre(partner.Actor, 2.0);
        BlockIs(partner, 0, 2.0, 6.0);
        var atPartner = Assert.Single(lead.Actor.Targets.Points);
        var atLead = Assert.Single(partner.Actor.Targets.Points);
        Assert.Equal((9.0, new TargetRow(2)), (atPartner.Time, atPartner.Value));
        Assert.Equal((7.0, new TargetRow(1)), (atLead.Time, atLead.Value));
        Assert.False(lead.VersionOf(1).Aimed);
        Assert.False(partner.VersionOf(0).Aimed);
        var face = Assert.Single(lead.Actor.Expressions.Points);
        Assert.Equal((9.5, Smile), (face.Time, face.Value));
    }

    [Fact]
    public void ThePlayheadIsPutInsideThreeOfTheLeadsActionsAndPastTheirTargetFlag()
    {
        var lead = Rows(Read()).Lead;

        Assert.Equal(
            [Activity.Running, Activity.Walking, Activity.Emoting],
            SelfTestChecks.ScrubTimes.Select(t => lead.At(t).Activity)
        );
        // The flag is at 9 s and the timeline ends at 18 s.
        Assert.InRange(SelfTestChecks.WindowTime, 9.5, 14.0);
    }

    [Fact]
    public void EveryStartAndMarkIsOnTheGroundNearTheAnchor()
    {
        var scene = Read();
        Assert.True(scene.AnchorPlaced);

        foreach (var actor in Assert.Single(scene.Choreographies).Actors.Select(a => a.Actor))
        {
            var moves = actor.Actions.OfType<MoveAction>().ToList();
            Assert.False(actor.Floats || moves.Exists(m => m.Floats));
            Assert.All(
                moves.Select(m => m.Mark).Prepend(actor.Position),
                place =>
                {
                    Assert.Equal(0f, place.Y);
                    Assert.InRange(place.Length(), 0f, LayoutReach);
                }
            );
        }
    }

    [Fact]
    public void TheLeadIsAlwaysNearerEachShotsAnchorThanThePartner()
    {
        var scene = Read();
        var (lead, partner) = Rows(scene);
        var anchors = scene.Tracks.Select(t => SceneGeometry.WorldAnchor(scene, t).Position).ToList();
        Assert.Equal(2, anchors.Count);

        foreach (var time in Times(LongestSeconds))
        foreach (var anchor in anchors)
        {
            var near = Vector3.Distance(lead.At(time).Position, anchor);
            var far = Vector3.Distance(partner.At(time).Position, anchor);
            Assert.True(
                near + 1f < far,
                $"At {time:0.00} s the lead is {near:0.00} y away and the partner {far:0.00} y"
            );
        }
    }

    [Fact]
    public void ThePlaylistOutlastsTheActorsAndEndsWithinAMinute()
    {
        var scene = Read();
        var state = Fixtures.EmptyPlaylistSession();
        Assert.Null(state.LoadScene(scene));
        var (playlist, loops) = state.SelectedPlaylistRow!.Value;
        var ends = Restored(scene).Ends;

        // 9.5 s watching, then 8.5 s following.
        Assert.Equal(18.0, playlist.Total, 0.01);
        Assert.All(ends, end => Assert.True(end.End <= playlist.Total));
        var timeline = TimelineLength.Of(ends, playlist, loops);
        Assert.False(timeline.Endless);
        Assert.InRange(timeline.Seconds, 0.0, LongestSeconds);
    }

    [Fact]
    public void TheShotsWatchThenFollowThePlaceholderLeadWithNoSmoothing()
    {
        var scene = Read();

        Assert.False(scene.Switchboard.Enabled);
        var playlist = Assert.Single(scene.Playlists);
        Assert.Equal([SelfTestChecks.WatchTrack, SelfTestChecks.FollowTrack], playlist.Entries.Select(e => e.TrackId));
        Assert.Equal(playlist.Id, scene.Choreographies[0].PlaylistId);
        Assert.Equal([AimMode.WatchTarget, AimMode.FollowTarget], scene.Tracks.Select(t => t.Aim));
        Assert.All(
            scene.Tracks,
            t => Assert.Equal(("Self-test Lead", null, 0f), (t.TargetName, t.TargetWorld, t.Smoothing))
        );
    }

    [Fact]
    public void TheCameraStaysNearTheAnchorAndClearOfTheLead()
    {
        var scene = Read();
        var lead = Rows(scene).Lead;
        var cut = 0.0;
        foreach (var track in scene.Tracks.Select(t => SceneGeometry.InWorld(scene, t)))
        {
            var evaluator = new TrackEvaluator(track);
            var characters = new NearbyCharacters();
            var tracker = new AimTracker(characters);
            foreach (var time in Times(evaluator.Duration))
            {
                var at = lead.At(cut + time);
                // A character's facing is their rotation turned half round.
                characters.Update([new LoadedCharacter("Self-test Lead", null, at.Position, at.Rotation + MathF.PI)]);
                var camera = tracker.Frame(evaluator, track, time, (float)Step)!.Value.Position;
                Assert.InRange(camera.Length(), 0f, LayoutReach);
                Assert.True(Vector3.Distance(camera, at.Position) > 2f, $"On the lead at {cut + time:0.00} s");
            }

            cut += evaluator.Duration;
        }
    }

    private static Scene Read() => SceneJson.Read(File.ReadAllText(SelfTestScene.FilePath()));

    /// <summary>The rows the Timeline has once <paramref name="scene"/> is open.</summary>
    private static ActorRows Restored(Scene scene)
    {
        var rows = new ActorRows();
        rows.Restore(new ChoreographySnapshot(ChoreographyPlaces.Entries(scene), null, null), RunsOf);
        return rows;
    }

    /// <summary>Both rows' schedules, their targets placed as the Timeline places them.</summary>
    private static (ActorSchedule Lead, ActorSchedule Partner) Rows(Scene scene)
    {
        var rows = Restored(scene);
        return (rows.Find(SelfTestChecks.LeadRow)!.Schedule, rows.Find(SelfTestChecks.PartnerRow)!.Schedule);
    }

    private static IEnumerable<double> Times(double end) =>
        Enumerable.Range(0, (int)(end / Step) + 1).Select(i => i * Step);
}
#endif
