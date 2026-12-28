using Vista.Core.Scenes;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Xunit;
using static Vista.Tests.Fixtures;
using static Vista.Tests.TrackRuns;

namespace Vista.Tests.Regression;

public class RegressionSceneTests
{
    /// <summary>The most a watched picture may tilt, 0.1° in radians: rounding.</summary>
    private const float TiltFloor = 0.1f * Deg;

    [Fact]
    public void TheSceneFileIsCurrent() =>
        RegressionFileIsCurrent(RegressionScene.FilePath(), SceneJson.Write(RegressionScene.Build()));

    [Fact]
    public void TheCasesFileIsCurrent() =>
        RegressionFileIsCurrent(RegressionScene.CasesFilePath(), RegressionScene.BuildCases());

    private static void RegressionFileIsCurrent(string path, string built) =>
        FileIsCurrent(path, built, RegressionScene.WriteVariable, "regression-scene");

    [Fact]
    public void TheSceneFileIsOffWithSlot1OnItsPlaylistOnProgram()
    {
        var scene = SceneJson.Read(File.ReadAllText(RegressionScene.FilePath()));

        Assert.False(scene.Switchboard.Enabled);
        var playlist = Assert.Single(scene.Playlists);
        Assert.Equal(new Slot(null, null, playlist.Id), scene.Switchboard.Slots[0]);
        SameAir(new OnAir(0, null, 0.0, new double?[10]), scene.Switchboard.Live);
    }

    [Fact]
    public void TheSceneHasOnlyItsDeclaredSnaps()
    {
        var scene = SceneJson.Read(File.ReadAllText(RegressionScene.FilePath()));
        Assert.Equal(RegressionScene.Cases.Count, scene.Tracks.Count);
        var problems = new List<string>();
        var entries = Assert.Single(scene.Playlists).Entries;
        foreach (var ((track, expected), entry) in scene.Tracks.Zip(RegressionScene.Cases).Zip(entries))
        {
            var world = SceneGeometry.InWorld(scene, track);
            // A watched track plays as its playlist entry does, with Guard standing at its anchor.
            var watches = world.Aim == AimMode.WatchTarget;
            var run = watches
                ? new Run(new PlaylistItem(entry.Id, world, entry.Loops), GuardStanding(world.Anchor.Position))
                : new Run(world);
            var steps = run.Snaps();
            if (steps.Count != expected.Snaps)
                problems.Add(
                    $"{track.Name}: {steps.Count} steps, {expected.Snaps} expected"
                        + string.Concat(steps.Select(s => $"\n  {s}"))
                );
            var twist = run.LargestTwist();
            if (world.Aim != AimMode.AimKeys && twist > PictureSpinLimit)
                problems.Add($"{track.Name}: the picture turns {twist / Deg:0.###}° in a frame");
            // Guard stands still in view and nothing rolls, so any tilt is one carried over a cut.
            if (watches && run.LargestTilt() is var tilt && !(tilt < TiltFloor))
                problems.Add($"{track.Name}: the picture tilts {tilt / Deg:0.###}°");
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
