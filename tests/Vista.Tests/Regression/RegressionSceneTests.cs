using System.Numerics;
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

    /// <summary>Somewhere in a zone for the grid's centre, so that positions are rounded as they are there.</summary>
    private static readonly Vector3 Centre = new(-95f, 50f, -10f);

    [Fact]
    public void TheCasesFileIsCurrent() =>
        FileIsCurrent(
            RegressionScene.CasesFilePath(),
            RegressionScene.BuildCases(),
            RegressionScene.WriteVariable,
            "self-test-scene"
        );

    [Fact]
    public void TheCasesHaveOnlyTheirDeclaredSnaps()
    {
        var scene = EmptyPlaylistScene();
        var problems = new List<string>();
        var tracks = RegressionScene.Tracks(Centre);
        foreach (var ((track, expected), entry) in tracks.Zip(RegressionScene.Cases).Zip(RegressionScene.Entries()))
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
