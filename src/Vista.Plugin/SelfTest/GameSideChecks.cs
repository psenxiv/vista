#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.SelfTest;

/// <summary>The checks of the game's side, made in Off with a hold of their own on the lead. Each reading is taken a frame after a write, before the next one.</summary>
internal sealed class GameSideChecks(GameSession game, ChoreographySession choreography)
{
    /// <summary>How long, in milliseconds, letting go of someone is tried before it counts as failed.</summary>
    public const long LetGoWait = 5000;

    /// <summary>How long, in milliseconds, the game is given to come back to the animation it played: an emote put back starts with its opening.</summary>
    private const long AnimationWait = 5000;

    /// <summary>How many frames the game is given to leave one mode and animation for another, since a started one shows a frame or more later.</summary>
    private const int SettleFrames = 10;

    /// <summary>Where the lead is put, from the scene's anchor, and which way they face there.</summary>
    private static readonly (Vector3 Offset, float Rotation)[] Places =
    [
        (new Vector3(1f, 0f, 0f), 0f),
        (new Vector3(0f, 0f, 1.5f), 1.5f),
        (new Vector3(-1f, 0f, -1f), -3f),
    ];

    /// <summary>How the model alone is moved: up, then aside.</summary>
    private static readonly Vector3[] Moves = [Vector3.UnitY, Vector3.UnitX];

    private readonly ActorPuppet puppet = new();

    /// <summary>Why the checks couldn't go on, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>True until the lead has been let go of.</summary>
    public bool Holds => puppet.Busy;

    /// <summary>Lets go of the lead when they're held; one who can't be written to now is let go of at a later call.</summary>
    public void LetGo(string reason) => puppet.LetGo(reason);

    /// <summary>Forgets the lead, writing nothing.</summary>
    public void Forget(string reason) => puppet.Forget(reason);

    /// <summary>The ground under <paramref name="lead"/> and every start and mark of the open scene, looked for as the Timeline does.</summary>
    public SelfTestResult Ground(GposeCharacter lead)
    {
        var feet = GposeCharacters.Where(lead, out _)?.Position;
        return SelfTestStageRules.Ground(
            feet?.Y,
            feet is { } at ? GroundAt(at) : null,
            [.. SelfTestStaging.Places(game.State.Scene).Select(place => (place.Place, GroundAt(place.At)))]
        );
    }

    /// <summary>Holds <paramref name="lead"/>, moves them and their model, and lets go, giving each result to <paramref name="report"/>; stops with <see cref="Refusal"/> when they can't be held or let go of.</summary>
    public IEnumerable<int> Run(GposeCharacter lead, Action<SelfTestResult> report)
    {
        Refusal = null;
        for (var until = After(LetGoWait); choreography.HoldsAnyone && Environment.TickCount64 < until; )
            yield return 0;
        if (choreography.HoldsAnyone)
        {
            Refusal = "the Timeline didn't let go of everyone";
            yield break;
        }

        var before = ActorReading.Of(lead);
        if (puppet.Take(lead) is { } refused)
        {
            Refusal = SelfTestStage.NotTaken("lead", refused);
            yield break;
        }

        var anchor = game.State.Scene.Anchor.Position;
        // Held still first, so that what they were doing isn't read as a fault of the first place.
        for (var i = 0; i < SettleFrames; i++)
        {
            Put(anchor, 0f);
            yield return 0;
        }

        var placed = new List<(Vector3, float, ActorRead?)>();
        foreach (var (offset, rotation) in Places)
        {
            Put(anchor + offset, rotation);
            yield return 0;
            placed.Add((anchor + offset, rotation, ActorReading.Of(lead)));
        }

        report(SelfTestStageRules.Placing(placed));

        var (last, facing) = Places[^1];
        var moves = new List<(Vector3?, Vector3, Vector3?)>();
        foreach (var by in Moves)
        {
            Put(anchor + last, facing);
            var expected = ActorReading.Of(lead) is { } held ? SelfTestStageRules.ModelOn(held) : anchor + last;
            try
            {
                ActorReading.MoveModel(lead, expected + by);
                var moved = ActorReading.Of(lead)?.ModelPosition;
                yield return 0;
                Plugin.Log.Information(
                    "[selftest] model moved from {From} to {To:l}, a frame later at {Now:l}",
                    expected,
                    $"{moved}",
                    $"{ActorReading.Of(lead)?.ModelPosition}"
                );
                Put(anchor + last, facing);
                yield return 0;
                moves.Add((moved, expected, ActorReading.Of(lead)?.ModelPosition));
            }
            finally
            {
                // Once let go of, by a fault, they're already as they were.
                if (Holds)
                    ActorReading.ReturnModel(lead);
            }
        }

        report(SelfTestStageRules.ModelPutBack(moves));

        LetGo("self-test");
        for (var until = After(LetGoWait); Holds && Environment.TickCount64 < until; LetGo("self-test"))
            yield return 0;
        if (Holds)
        {
            Refusal = "the lead couldn't be let go of";
            yield break;
        }

        for (var i = 0; i < SettleFrames; i++)
            yield return 0;
        var (after, since) = (ActorReading.Of(lead), Environment.TickCount64);
        while (after?.Timeline != before?.Timeline && Environment.TickCount64 - since < AnimationWait)
        {
            yield return 0;
            after = ActorReading.Of(lead);
        }

        Plugin.Log.Information(
            "[selftest] waited {Frames} frames and {Waited} ms after letting go",
            SettleFrames,
            Environment.TickCount64 - since
        );

        report(SelfTestStageRules.ModelSeen([.. Moves.Select(by => Seen(lead, by))]));
        report(SelfTestStageRules.LettingGo(before, after));
    }

    /// <summary>Has the puppet stand the lead there, playing the idle.</summary>
    private void Put(Vector3 place, float rotation) =>
        puppet.Place(
            new ActorDirection(
                new ActorMoment(place, rotation, Activity.Standing, null, 0.0, null, 0.0, 1f, Grounded: false),
                null,
                default,
                null,
                null,
                null,
                null
            ),
            gaze: null,
            face: null,
            aimAt: null,
            still: false,
            dragging: false,
            restart: false
        );

    /// <summary>Moves the lead's model alone by <paramref name="by"/> and looks them up as the cameras do, then puts the model back, all before anything is drawn: where it was asked to stand, and where it was seen to.</summary>
    private (Vector3 Asked, Vector3? Seen) Seen(GposeCharacter lead, Vector3 by)
    {
        if (ActorReading.Of(lead) is not { } was)
            return (default, null);
        var feet = was.Position + by;
        try
        {
            ActorReading.MoveModel(lead, SelfTestStageRules.ModelOn(was with { Position = feet }));
            game.RefreshCharacters();
            return (feet, game.Characters.FindCharacter(lead.Name, CharacterTable.WorldAt(lead.Index), feet)?.Position);
        }
        finally
        {
            ActorReading.MoveModel(lead, was.ModelPosition);
            game.RefreshCharacters();
        }
    }

    private static float? GroundAt(Vector3 place) => Game.Ground.Within(place, Footing.Reach);

    private static long After(long milliseconds) => Environment.TickCount64 + milliseconds;
}
#endif
