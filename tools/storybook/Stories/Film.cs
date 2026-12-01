using System.Numerics;
using Storybook.Fakes;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Plugin.Choreography;

namespace Storybook.Stories;

/// <summary>A choreography filmed by a playlist, which plays by itself once it's open: C for a camera to move yourself, O for what the timeline draws.</summary>
internal abstract class Film : TimelineStory
{
    // A bigger step in time than this has been jumped, so the camera doesn't ease across it.
    private const double Jump = 0.3;

    private readonly Dictionary<Guid, TrackEvaluator> evaluators;
    private readonly NearbyCharacters nearby = new();
    private readonly AimTracker aim;
    private bool filmed = true;
    private bool started;
    private (int Index, double Time) last = (-1, 0.0);
    private float step;

    protected Film(int characters, Func<TimelineStory, int, ActorAction[]> actions, Staging staging, Scene scene)
        : base(characters, actions, staging)
    {
        aim = new AimTracker(nearby);
        Game.State.LoadScene(scene);
        evaluators = Game.State.Scene.Tracks.ToDictionary(track => track.Id, track => new TrackEvaluator(track));
        World.Shot = () => filmed ? Frame() : null;
        World.Overlaid = false;
        Session.Drag(0.0);
    }

    /// <summary>A scene of <paramref name="tracks"/>, with a playlist that plays each in turn.</summary>
    public static Scene Of(IReadOnlyList<Track> tracks)
    {
        var scene = SceneEditing.New();
        var playlist = PlaylistEditing.Selected(scene);
        scene = PlaylistEditing.Remove(scene, [.. playlist.Entries.Select(entry => entry.Id)]);
        return PlaylistEditing.Add(scene with { Tracks = tracks }, [.. tracks.Select(track => track.Id)]);
    }

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        step = dt;
        base.Draw(origin, size, dt);
        // It stands still for a picture.
        if (!started && dt > 0f)
            Session.Restart();
        started |= dt > 0f;
    }

    public override void Press(char key, bool ctrl)
    {
        if (key == 'c')
            filmed = !filmed;
        else if (key == 'o')
            World.Overlaid = !World.Overlaid;
        else
            base.Press(key, ctrl);
    }

    /// <summary>The playlist's frame at the playhead.</summary>
    private CameraState? Frame()
    {
        if (Game.State.SelectedPlaylistRow is not var (timeline, _))
            return null;
        var now = Session.Playhead;
        var at = timeline.At(now);
        if (at.Index != last.Index || Math.Abs(now - last.Time) > Jump)
            aim.Reset();
        last = (at.Index, now);

        nearby.Update([
            .. GposeCharacters.Everyone.Select(who =>
            {
                var (place, facing) = GposeCharacters.Places[who.Index];
                return new LoadedCharacter(who.Name, null, Stories.World.OnGround(place.X, place.Z), facing);
            }),
        ]);
        var entry = PlaylistEditing.Selected(Game.State.Scene).Entries[at.Index];
        var track = SceneEditing.Get(Game.State.Scene, entry.TrackId);
        return aim.Frame(evaluators[entry.TrackId], track, at.Time, step);
    }
}

internal class TheShow()
    : Film(
        Stories.Show.Everyone,
        (story, i) =>
            Stories.Show.ActionsOf(
                i,
                (name, seconds, start, facing) =>
                    ((TheShow)story).Does(name, new EmoteLength.Seconds(seconds), facing, start) with
                    {
                        TurnSpeed = 20f,
                    }
            ),
        new Staging(Stories.Show.HomeOf, NameOf, _ => 0f, 34f),
        Stories.Show.Filmed()
    )
{
    public override string Name => "Show/Half a minute";

    protected override bool ShowsWindow => false;
}

internal sealed class TheShowWithItsTimeline : TheShow
{
    public override string Name => "Show/With its timeline";

    protected override bool ShowsWindow => true;
}
