using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;
using Storybook.Fakes;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Plugin;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Storybook.Stories;

/// <summary>Where a story's characters start, what they're called, the ground, how far it's drawn, and the set, if any.</summary>
internal sealed record Staging(
    Func<int, Vector3> Home,
    Func<int, string> Name,
    Func<Vector2, float> Ground,
    float Edge,
    Stage? Stage = null
);

/// <summary>The Timeline over the world as it draws it.</summary>
internal abstract class TimelineStory : Story
{
    private const int FirstIndex = 201;
    private const ushort HomeWorld = 74;

    // The made-up characters' races, as the game numbers them: Midlander and Elezen men and women, and a Lalafell.
    private static readonly int[] Races = [101, 201, 501, 601, 1101];

    private readonly TimelineWindow window;
    private readonly FilePickerWindow picker;
    private readonly PointGizmo gizmo = new();
    private readonly Staging staging;
    private Dictionary<string, uint>? ids;
    private bool placed;

    protected TimelineStory(
        int characters,
        Func<TimelineStory, int, ActorAction[]> actions,
        Staging? staging = null,
        Scene? scene = null,
        Func<int, ChangePoints<ActorTarget>>? targets = null,
        Func<TimelineStory, int, ChangePoints<ActorExpression>>? expressions = null,
        Func<int, ChangePoints<ActorSitting>>? sitting = null
    )
    {
        this.staging = staging ?? new Staging(HomeOf, NameOf, Ground.Hill, 16f);
        Ground.Shape = this.staging.Ground;
        GposeCharacters.Everyone.Clear();
        for (var i = 0; i < characters; i++)
            Join(i);
        Game = FakeGame.In(CameraMode.View);
        if (scene is not null)
            Game.State.LoadScene(scene);
        Session = new ChoreographySession(Game, new Faults(() => Game.State.Mode), Config);
        picker = new FilePickerWindow(Game, new SceneFiles(new Configuration(), Game));
        picker.AddChoreographies(new ChoreographyPickerSource(Game.State, Session));
        var guide = new GuideWindow(Fake.Of<IFontAtlas>(("NewDelegateFontHandle", _ => Fake.Of<IFontHandle>())));
        window = new TimelineWindow(Game, Config, Session, gizmo, picker, guide);
        Set = new World(Session, gizmo) { Edge = this.staging.Edge, Stage = this.staging.Stage };

        var entries = Enumerable
            .Range(0, characters)
            .Select(i =>
                Entry(
                    i,
                    actions(this, i),
                    targets?.Invoke(i) ?? ChangePoints<ActorTarget>.None,
                    expressions?.Invoke(this, i) ?? ChangePoints<ActorExpression>.None,
                    sitting?.Invoke(i) ?? ChangePoints<ActorSitting>.None
                )
            );
        Game.State.SetChoreographyActors([.. entries.Where(entry => entry.Actor.Actions.Count > 0)]);
        window.OnOpen();
        // The rows are read from the scene on the first update, so the stories can select in them.
        Session.Watch();
        Session.Drag(8.2);
    }

    protected GameSession Game { get; }

    /// <summary>The settings the Timeline keeps its Inspector's width in.</summary>
    protected Configuration Config { get; } = new();

    protected World Set { get; }

    /// <summary>Whether the Timeline itself is drawn, over the world.</summary>
    protected virtual bool ShowsWindow => true;

    /// <summary>The most of the space's height the Timeline takes.</summary>
    protected virtual float PanelShare => 1f;

    /// <summary>The Timeline's height when there's room.</summary>
    protected virtual float PanelHeight => 460f;

    /// <summary>How far the Timeline is under the picture, or null to leave it where it's dragged.</summary>
    protected virtual float? PanelDrop => null;

    protected ChoreographySession Session { get; }

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Session.Watch();
        Session.MoveOn(null, dt);
        Session.Place();
        Set.Draw(origin, size);
        if (!ShowsWindow)
            return;
        var height = MathF.Min(PanelHeight, size.Y * PanelShare);
        var at = origin + new Vector2(20f, size.Y - height - 30f);
        if (PanelDrop is { } drop)
            ImGui.SetNextWindowPos(at + new Vector2(0f, drop * (height + 40f)));
        at = Vector2.Max(at, origin + new Vector2(20f));
        var room = new Vector2(size.X - 40f, height);
        // The stories share one window, which would stay as the last one left it.
        if (!placed && PanelDrop is null)
        {
            ImGui.SetWindowPos(window.WindowName, at);
            ImGui.SetWindowSize(window.WindowName, room * ImGuiHelpers.GlobalScale);
        }

        placed = true;
        ShowWindow(window, at, room);
        if (picker.IsOpen)
            ShowWindow(picker, origin + new Vector2(MathF.Max(20f, size.X - 520f), 20f), picker.Size ?? Vector2.Zero);
    }

    /// <summary>Hides the Timeline's Inspector, as its toggle does.</summary>
    protected void HideInspector() => window.ShowInspector(false);

    /// <summary>Folds the rows under an actor's action row, as their chevron does.</summary>
    protected void Fold(int row)
    {
        var field = typeof(TimelineWindow).GetField("timeline", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((TimelineRows)field.GetValue(window)!).Fold(row);
    }

    /// <summary>Opens the picker of the scene's choreographies.</summary>
    protected void ShowChoreographies() => picker.Show(FilePickerKind.Choreography);

    public override void Press(char key, bool ctrl)
    {
        if (key == ' ' && ctrl)
            Session.GoToStart();
        else if (key == ' ')
            Session.TogglePlay();
        else if (key is (char)8 or (char)127)
            Session.DeleteSelected();
        else if (ctrl && key == 'z')
            Session.Undo();
        else if (ctrl && key == 'y')
            Session.Redo();
        else if (key == 'r')
            gizmo.Toggle();
    }

    protected EmoteAction Does(string emote, EmoteLength length, float? facing = null, double? start = null) =>
        new(start, IdOf(emote), length, facing);

    /// <summary>The game's expression called <paramref name="name"/>.</summary>
    protected ActorExpression Face(string name) => new(Session.Expressions.Search(name)[0].Id);

    /// <summary>The offered emote called <paramref name="emote"/>, or a seat's sit, which old blocks still play.</summary>
    private uint IdOf(string emote)
    {
        var sits = Enum.GetValues<SeatKind>().Select(kind => Session.Seats(kind)?.Sit).OfType<uint>();
        ids ??= Session
            .Emotes.Search(string.Empty)
            .Concat(sits.Select(Session.Emotes.Find).OfType<GameEmote>())
            .ToDictionary(e => e.Name, e => e.Id);
        return ids[emote];
    }

    /// <summary>Drives the mouse over a story's first frames: to <paramref name="at"/>, pressed and let go. Call each frame with its number from 0, before drawing.</summary>
    protected static void Click(int frame, Vector2 at)
    {
        var io = ImGui.GetIO();
        if (frame == 0)
            io.AddMousePosEvent(at.X, at.Y);
        if (frame is 1 or 2)
            io.AddMouseButtonEvent(0, frame == 1);
    }

    /// <summary>Drags the mouse over a story's first frames: from <paramref name="at"/> to <paramref name="by"/> pixels right of it, and let go only after its picture is taken. Call each frame with its number from 0, after drawing.</summary>
    protected static void DragRight(int frame, Vector2 at, float by)
    {
        var io = ImGui.GetIO();
        if (frame == 0)
            io.AddMousePosEvent(at.X, at.Y);
        else if (frame == 1)
            io.AddMouseButtonEvent(0, true);
        else if (frame == 2)
            // In one step, leaving a frame for the rows, drawn before the Inspector, to show what the drag made.
            io.AddMousePosEvent(at.X + by, at.Y);
        else if (frame == 5)
            io.AddMouseButtonEvent(0, false);
    }

    protected static string NameOf(int i)
    {
        string[] names = ["Mira Vale", "Tomas Reed", "Old Guard", "Bard", "Innkeep", "Lina"];
        return i < names.Length ? names[i] : $"Villager {i - names.Length + 1}";
    }

    protected void Join(int i)
    {
        GposeCharacters.Everyone.Add(
            new GposeCharacter(FirstIndex + i, staging.Name(i), ObjectKind.Pc, (ulong)i, 0)
            {
                NameBytes = [],
                WorldId = HomeWorld,
            }
        );
        GposeCharacters.Places[FirstIndex + i] = (staging.Home(i), 0f);
    }

    protected static Vector3 HomeOf(int i) => new(-9f + (i % 8 * 2.6f), 0f, -6f + (i / 8 * 2.5f));

    private ActorEntry Entry(
        int i,
        ActorAction[] actions,
        ChangePoints<ActorTarget> targets,
        ChangePoints<ActorExpression> expressions,
        ChangePoints<ActorSitting> sitting
    ) =>
        new(
            i + 1,
            new ActorCharacter(
                staging.Name(i),
                HomeWorld,
                CharacterKind.Player,
                Races[i % Races.Length],
                FirstIndex + i
            ),
            new Actor(staging.Home(i), 0f, actions)
            {
                Targets = targets,
                Expressions = expressions,
                Sitting = sitting,
            }
        );
}

/// <summary>Two actors, the first looking at the second, waving at them, then at no one, then at the camera and bowing, smiling and then wincing; the second frowning as they walk.</summary>
internal class TimelineWithTargets : TimelineStory
{
    public TimelineWithTargets()
        : base(
            2,
            (story, i) => Cast((TimelineWithTargets)story, i),
            targets: TargetsOf,
            expressions: (story, i) => ExpressionsOf((TimelineWithTargets)story, i)
        ) => Session.SelectRow(1);

    public override string Name => "Timeline/Targets";

    private static ActorAction[] Cast(TimelineWithTargets s, int i) =>
        i == 0
            ?
            [
                s.Does("Wave", new EmoteLength.Times(2), start: 2.0),
                s.Does("Bow", new EmoteLength.Times(1), start: 12.0),
            ]
            : [new MoveAction(1.0, World.OnGround(-2f, 4f), Gait.Walk)];

    private static ChangePoints<ActorTarget> TargetsOf(int i) =>
        i == 0
            ? new([
                new ChangePoint<ActorTarget>(0.0, new TargetRow(2)),
                new(10.0, ActorTarget.Nobody),
                new(11.5, ActorTarget.Camera),
            ])
            : ChangePoints<ActorTarget>.None;

    private static ChangePoints<ActorExpression> ExpressionsOf(TimelineWithTargets s, int i) =>
        i == 0
            ? new([
                new ChangePoint<ActorExpression>(1.5, s.Face("Smile")),
                new(9.0, s.Face("Ouch")),
                new(13.0, ActorExpression.None),
            ])
            : new([new ChangePoint<ActorExpression>(0.5, s.Face("Furrow"))]);
}

/// <summary>Two actors, the first sitting in a chair, then on the ground in an alternate pose with a higher seat, then standing; the second with a smile.</summary>
internal class TimelineWithSitting : TimelineStory
{
    public TimelineWithSitting()
        : base(
            2,
            (story, i) => Cast((TimelineWithSitting)story, i),
            expressions: (story, i) =>
                i == 0
                    ? ChangePoints<ActorExpression>.None
                    : new([new ChangePoint<ActorExpression>(0.5, ((TimelineWithSitting)story).Face("Furrow"))]),
            sitting: SittingOf
        ) => Session.SelectRow(1);

    public override string Name => "Timeline/Sitting";

    private static ActorAction[] Cast(TimelineWithSitting s, int i) =>
        i == 0
            ?
            [
                s.Does("Wave", new EmoteLength.Times(2), start: 3.0),
                s.Does("Bow", new EmoteLength.Times(1), start: 9.0),
            ]
            : [new MoveAction(1.0, World.OnGround(-2f, 4f), Gait.Walk)];

    private static ChangePoints<ActorSitting> SittingOf(int i) =>
        i == 0
            ? new([
                new ChangePoint<ActorSitting>(1.0, new ActorSitting(SeatKind.Chair)),
                new(8.0, new ActorSitting(SeatKind.Ground, 2, 0.15f, 0.1f)),
                new(14.0, ActorSitting.Standing),
            ])
            : ChangePoints<ActorSitting>.None;
}

/// <summary>The same, with the playhead in the chair and only the actor selected, so the Inspector shows Chair and no settings of the seat.</summary>
internal sealed class TimelineSeatedAtThePlayhead : TimelineWithSitting
{
    private bool there;

    public TimelineSeatedAtThePlayhead() => Session.SelectRow(1);

    public override string Name => "Timeline/Sitting, seated at the playhead";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        base.Draw(origin, size, dt);
        if (!there)
            Session.Drag(4.0);
        there = true;
    }
}

/// <summary>The emote search open, with a chair beside the emotes that have a seated version.</summary>
internal sealed class TimelineSearchingEmotes : TimelineWithSitting
{
    // Where the Inspector's search is in the picture.
    private static readonly Vector2 Search = new(850f, 150f);
    private int frame;

    public override string Name => "Timeline/Searching emotes";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Click(frame++, Search);
        base.Draw(origin, size, dt);
    }
}

internal sealed class TimelineWithASeatSelected : TimelineWithSitting
{
    public TimelineWithASeatSelected() => Session.SelectFlag(1, new FlagAt(FlagLane.Sitting, 1));

    public override string Name => "Timeline/Sitting, a seat selected";
}

internal sealed class TimelineWithAFlagSelected : TimelineWithTargets
{
    public TimelineWithAFlagSelected() => Session.SelectFlag(1, new FlagAt(FlagLane.Target, 2));

    public override string Name => "Timeline/Targets, a flag selected";
}

/// <summary>The playhead at 5 s and the flag at 11.5 s selected, so what holds at the playhead differs from the flag's own target.</summary>
internal sealed class TimelineWithAFlagFarFromThePlayhead : TimelineWithTargets
{
    public TimelineWithAFlagFarFromThePlayhead()
    {
        Session.SelectFlag(1, new FlagAt(FlagLane.Target, 2));
        Session.Drag(5.0);
    }

    public override string Name => "Timeline/Targets, a flag far from the playhead";
}

/// <summary>The playhead on the ground's sit and the chair's flag selected, at the narrowest Inspector.</summary>
internal sealed class TimelineWithAChairSelected : TimelineWithSitting
{
    public TimelineWithAChairSelected()
    {
        Config.InspectorWidth = PanelWidth.Inspector.Min;
        Session.SelectFlag(1, new FlagAt(FlagLane.Sitting, 0));
        Session.Drag(10.0);
    }

    public override string Name => "Timeline/Sitting, a chair selected, narrowest";
}

internal sealed class TimelineWithAnExpressionSelected : TimelineWithTargets
{
    public TimelineWithAnExpressionSelected() => Session.SelectFlag(1, new FlagAt(FlagLane.Expression, 1));

    public override string Name => "Timeline/Targets, an expression selected";
}

internal sealed class TimelineWithTargetsFolded : TimelineWithTargets
{
    public TimelineWithTargetsFolded() => Fold(1);

    public override string Name => "Timeline/Targets folded";
}

internal sealed class TimelineWithAnAimedEmote : TimelineWithTargets
{
    public TimelineWithAnAimedEmote() => Session.SelectAction(1, 0);

    public override string Name => "Timeline/Targets, an aimed emote selected";
}

internal sealed class TimelineWorldWithATarget : TimelineWithTargets
{
    public override string Name => "Timeline/Targets, the world";

    protected override bool ShowsWindow => false;
}

internal class TimelineWithActors : TimelineStory
{
    private static readonly EmoteLength Once = new EmoteLength.Times(1);
    private static readonly EmoteLength Open = new EmoteLength.Open();

    public TimelineWithActors()
        : this(6) { }

    protected TimelineWithActors(
        int characters,
        Staging? staging = null,
        Func<int, ChangePoints<ActorTarget>>? targets = null
    )
        : base(characters, (story, i) => Cast((TimelineWithActors)story, i), staging, targets: targets) { }

    public override string Name => "Timeline/Six actors";

    private static MoveAction Walk(float x, float z, double? start = null, float? facing = null) =>
        new(start, World.OnGround(x, z), Gait.Walk, facing);

    private static ActorAction[] Cast(TimelineWithActors s, int i) =>
        (i % 6) switch
        {
            0 =>
            [
                Walk(-9f, 0f, 0.0),
                Walk(-4f, 2f, facing: 1.5f),
                s.Does("Wave", new EmoteLength.Times(2)),
                s.Does("Bow", Once, 3f),
            ],
            1 =>
            [
                new MoveAction(2.0 + (i / 6), new Vector3(-6f, 0f, 8f), Gait.Run),
                s.Does("Cheer", new EmoteLength.Times(3), start: 6.0),
                Walk(-2f, 9f, 24.0) with
                {
                    Speed = 1.4f,
                },
            ],
            2 => [s.Does("Bow", Once, start: 3.0), s.Does("Clap", new EmoteLength.Seconds(9.0), start: 12.0)],
            3 => [Walk(0f, -1f, 1.0), s.Does("Step Dance", Open)],
            4 => [s.Does("Sit on Ground", Open, start: 0.0), Walk(6f, 3f, 18.0)],
            _ => [new MoveAction(4.0, World.OnGround(9f, 1f), Gait.Run), s.Does("Psych", Once)],
        };
}

internal sealed class TimelineWithAnEmoteSelected : TimelineWithActors
{
    public TimelineWithAnEmoteSelected() => Session.SelectAction(1, 2);

    public override string Name => "Timeline/An emote selected";
}

internal sealed class TimelineWithAMoveSelected : TimelineWithActors
{
    public TimelineWithAMoveSelected() => Session.SelectAction(2, 2);

    public override string Name => "Timeline/A move selected";
}

/// <summary>Cheer's Times field dragged from 3 to 6 and still held, with its block six runs long.</summary>
internal class TimelineDraggingTimes : TimelineWithActors
{
    private int frame;

    public TimelineDraggingTimes() => Session.SelectAction(2, 1);

    public override string Name => "Timeline/Dragging a field, times";

    /// <summary>Where the field is in the picture.</summary>
    protected virtual Vector2 Field => new(800f, 402f);

    /// <summary>How far it's dragged: here three more runs, at 20 pixels a run.</summary>
    protected virtual float By => 60f;

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        base.Draw(origin, size, dt);
        DragRight(frame++, Field, By);
    }
}

/// <summary>The first walk's Speed field dragged down and still held, pushing along the walk and the emotes joined after it.</summary>
internal sealed class TimelineDraggingSpeed : TimelineDraggingTimes
{
    public TimelineDraggingSpeed() => Session.SelectAction(1, 0);

    public override string Name => "Timeline/Dragging a field, speed";

    // Clear of the field the last story pressed, or this press would be a double-click.
    protected override Vector2 Field => new(830f, 405f);

    protected override float By => -60f;
}

/// <summary>A chair flag's Seat height field dragged up and still held.</summary>
internal sealed class TimelineDraggingASeat : TimelineWithSitting
{
    // Where the field is in the picture.
    private static readonly Vector2 Field = new(800f, 430f);
    private int frame;

    public TimelineDraggingASeat() => Session.SelectFlag(1, new FlagAt(FlagLane.Sitting, 0));

    public override string Name => "Timeline/Dragging a field, a seat";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        base.Draw(origin, size, dt);
        DragRight(frame++, Field, 50f);
    }
}

internal sealed class TimelineWithSeveralActionsSelected : TimelineWithActors
{
    public TimelineWithSeveralActionsSelected() => PickThree(Session);

    public override string Name => "Timeline/Three actions selected";

    /// <summary>Selects a dance, a cheer and then a wave, whose actors' rows are in the other order.</summary>
    internal static void PickThree(ChoreographySession session)
    {
        session.SelectAction(4, 1);
        session.PickAction(2, 1);
        session.PickAction(1, 2);
    }
}

internal sealed class TimelineWithSeveralActionsNarrowest : TimelineWithActors
{
    public TimelineWithSeveralActionsNarrowest()
    {
        Config.InspectorWidth = PanelWidth.Inspector.Min;
        TimelineWithSeveralActionsSelected.PickThree(Session);
    }

    public override string Name => "Timeline/Three actions selected, narrowest";
}

/// <summary>The window at its smallest height and the Inspector at its narrowest, with a move selected.</summary>
internal class TimelineSmallestWithAMove : TimelineWithActors
{
    public TimelineSmallestWithAMove()
    {
        Config.InspectorWidth = PanelWidth.Inspector.Min;
        Session.SelectAction(2, 2);
    }

    public override string Name => "Timeline/Smallest, a move selected";

    protected override float PanelHeight => 320f;
}

internal sealed class TimelineSmallestWithAnEmote : TimelineSmallestWithAMove
{
    public TimelineSmallestWithAnEmote() => Session.SelectAction(1, 2);

    public override string Name => "Timeline/Smallest, an emote selected";
}

internal sealed class TimelineSmallestWithSeveralActions : TimelineSmallestWithAMove
{
    public TimelineSmallestWithSeveralActions() => TimelineWithSeveralActionsSelected.PickThree(Session);

    public override string Name => "Timeline/Smallest, three actions selected";
}

internal sealed class TimelineWithTheInspectorHidden : TimelineWithActors
{
    public TimelineWithTheInspectorHidden()
    {
        Session.SelectAction(2, 2);
        HideInspector();
    }

    public override string Name => "Timeline/Inspector hidden";
}

internal sealed class TimelineWithTheInspectorNarrowest : TimelineWithActors
{
    public TimelineWithTheInspectorNarrowest()
    {
        Config.InspectorWidth = PanelWidth.Inspector.Min;
        Session.SelectAction(2, 2);
    }

    public override string Name => "Timeline/Inspector narrowest";
}

internal sealed class TimelineWithAnActorSelected : TimelineWithActors
{
    public TimelineWithAnActorSelected() => Session.SelectRow(4);

    public override string Name => "Timeline/An actor selected";
}

/// <summary>The Target list open, with its search, over the other actors and a character not on the timeline.</summary>
internal class TimelineSearchingTargets : TimelineWithActors
{
    // Where the Inspector's Target list is in the picture.
    private static readonly Vector2 Target = new(850f, 221f);

    public TimelineSearchingTargets()
    {
        Join(6);
        Session.SelectRow(4);
    }

    public override string Name => "Timeline/Searching targets";

    protected int Frame { get; private set; }

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Click(Frame++, Target);
        base.Draw(origin, size, dt);
    }
}

/// <summary>The same with "l" typed: Lina first, whose name starts with it, then those whose names contain it.</summary>
internal class TimelineWithTargetsFound : TimelineSearchingTargets
{
    // The first frame the search has the keyboard; a picture is taken so soon after that it still shows the hint.
    private const int Types = 4;

    protected virtual char Typed => 'l';

    public override string Name => "Timeline/Searching targets, found";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        if (Frame == Types)
            ImGui.GetIO().AddInputCharacter(Typed);
        base.Draw(origin, size, dt);
    }
}

/// <summary>The same with a letter in nobody's name typed.</summary>
internal sealed class TimelineWithNoTargetsFound : TimelineWithTargetsFound
{
    protected override char Typed => 'z';

    public override string Name => "Timeline/Searching targets, none found";
}

/// <summary>The mouse on Place on ground, greyed since the start is on the ground.</summary>
internal class TimelineWithAStartOnTheGround : TimelineWithActors
{
    public TimelineWithAStartOnTheGround() => Session.SelectRow(4);

    public override string Name => "Timeline/A greyed button, on the ground";

    /// <summary>Where the button is in the picture.</summary>
    protected virtual Vector2 Button => new(850f, 335f);

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        ImGui.GetIO().AddMousePosEvent(Button.X, Button.Y);
        base.Draw(origin, size, dt);
    }
}

/// <summary>The mouse on Move start to camera, greyed in View.</summary>
internal sealed class TimelineWithAStartToMoveInEdit : TimelineWithAStartOnTheGround
{
    public override string Name => "Timeline/A greyed button, only in Edit";

    protected override Vector2 Button => new(850f, 365f);
}

internal sealed class TimelineWithTwentyActors : TimelineWithActors
{
    public TimelineWithTwentyActors()
        : base(20) => Session.SelectAction(1, 1);

    public override string Name => "Timeline/Twenty actors";
}

internal sealed class TimelineWithChoreographies : TimelineWithActors
{
    public TimelineWithChoreographies()
    {
        var first = Game.State.Scene.SelectedChoreographyId;
        Game.State.NewChoreography("The handover");
        Game.State.NewChoreography("Arrival at the gate");
        Game.State.SelectChoreography(first);
        Game.State.RenameChoreography(first, "The duel at the old mill, take two");
        ShowChoreographies();
    }

    public override string Name => "Timeline/Choreographies";
}

internal sealed class TimelineWithAnEmptyPlaylist : TimelineWithActors
{
    public TimelineWithAnEmptyPlaylist()
    {
        FakeGame.Enter(Game, CameraMode.Editing);
        Game.State.NewPlaylist("Second unit");
        FakeGame.Enter(Game, CameraMode.View);
    }

    public override string Name => "Timeline/An empty playlist";
}

internal sealed class TimelineWithTheSwitchboard : TimelineWithActors
{
    public TimelineWithTheSwitchboard()
    {
        FakeGame.Enter(Game, CameraMode.Editing);
        Game.State.SetUseSwitchboard(true);
        FakeGame.Enter(Game, CameraMode.View);
    }

    public override string Name => "Timeline/The switchboard in use";
}

internal sealed class TimelineInLive : TimelineWithActors
{
    public TimelineInLive() => FakeGame.Enter(Game, CameraMode.Live);

    public override string Name => "Timeline/In Live";
}

internal sealed class TimelineOff : TimelineWithActors
{
    public TimelineOff() => FakeGame.Enter(Game, CameraMode.Off);

    public override string Name => "Timeline/Off";
}

internal sealed class TimelineWithNobody() : TimelineStory(6, (_, _) => [])
{
    public override string Name => "Timeline/Nobody yet";
}

internal sealed class TimelineAtTheEnd : TimelineWithActors
{
    private bool there;

    public TimelineAtTheEnd()
        : base(20) => Session.SelectRow(5);

    public override string Name => "Timeline/At the end";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        base.Draw(origin, size, dt);
        if (!there)
            Session.Drag(Session.End.Seconds);
        there = true;
    }
}

internal sealed class TimelineWithAnActorMissing : TimelineWithActors
{
    public TimelineWithAnActorMissing()
    {
        GposeCharacters.Everyone.RemoveAt(4);
        Join(6);
        Session.SelectRow(5);
    }

    public override string Name => "Timeline/An actor missing";
}

/// <summary>An actor with flags gone and one of them selected, at the narrowest Inspector: only the flag's own list can be used, and the list of who can take their actions is open on two who can.</summary>
internal sealed class TimelineWithAMissingActorsFlag : TimelineWithTargets
{
    // Where the list of who can take their actions is in the picture.
    private static readonly Vector2 Give = new(750f, 248f);
    private int frame;

    public TimelineWithAMissingActorsFlag()
    {
        Config.InspectorWidth = PanelWidth.Inspector.Min;
        GposeCharacters.Everyone.RemoveAt(0);
        Join(6);
        Join(7);
        Session.SelectFlag(1, new FlagAt(FlagLane.Target, 2));
    }

    public override string Name => "Timeline/An actor missing, a flag selected";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Click(frame++, Give);
        base.Draw(origin, size, dt);
    }
}

/// <summary>An actor gone with one of their actions selected.</summary>
internal sealed class TimelineWithAMissingActorsAction : TimelineWithActors
{
    public TimelineWithAMissingActorsAction()
    {
        GposeCharacters.Everyone.RemoveAt(4);
        Join(6);
        Session.SelectAction(5, 1);
    }

    public override string Name => "Timeline/An actor missing, an action selected";
}

/// <summary>An actor gone with several actions selected, the last of them theirs.</summary>
internal sealed class TimelineWithAMissingActorsActions : TimelineWithActors
{
    public TimelineWithAMissingActorsActions()
    {
        GposeCharacters.Everyone.RemoveAt(4);
        Join(6);
        Session.SelectAction(2, 1);
        Session.PickAction(5, 0);
        Session.PickAction(5, 1);
    }

    public override string Name => "Timeline/An actor missing, several actions selected";
}

/// <summary>An actor selected, and the mouse over another's blocks.</summary>
internal sealed class TimelineWithAnotherHovered : TimelineWithActors
{
    // On Bard's Step Dance.
    private static readonly Vector2 Mouse = new(400f, 299f);

    public TimelineWithAnotherHovered() => Session.SelectRow(1);

    public override string Name => "Timeline/An actor selected, another hovered";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        ImGui.GetIO().AddMousePosEvent(Mouse.X, Mouse.Y);
        base.Draw(origin, size, dt);
    }
}

/// <summary>An actor gone with nobody to take their actions.</summary>
internal sealed class TimelineWithNobodyToTakeOver : TimelineWithActors
{
    public TimelineWithNobodyToTakeOver()
    {
        GposeCharacters.Everyone.RemoveAt(4);
        Session.SelectRow(5);
    }

    public override string Name => "Timeline/An actor missing, nobody to take over";
}

/// <summary>A block held by the mouse, dragged later along its row.</summary>
internal sealed class TimelineWithABlockDragged : TimelineWithActors
{
    // On Tomas Reed's Cheer, and how far right it's dragged.
    private static readonly Vector2 Mouse = new(250f, 243f);
    private const float Dragged = 40f;
    private int frame;

    public override string Name => "Timeline/A block dragged";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        base.Draw(origin, size, dt);
        // Let go of once the last frame's picture is drawn, so that the next story starts with nothing held.
        var io = ImGui.GetIO();
        if (frame == 1)
            io.AddMousePosEvent(Mouse.X, Mouse.Y);
        else if (frame == 2)
            io.AddMouseButtonEvent(0, true);
        else if (frame == 3)
            io.AddMousePosEvent(Mouse.X + Dragged, Mouse.Y);
        else if (frame == 5)
            io.AddMouseButtonEvent(0, false);
        frame++;
    }
}

/// <summary>Two actors with labels, one of them missing, their labels in the list of several actions too.</summary>
internal sealed class TimelineWithLabels : TimelineWithActors
{
    public TimelineWithLabels()
    {
        Session.Label(1, "Lead");
        Session.Label(5, "Landlord");
        GposeCharacters.Everyone.RemoveAt(4);
        Session.SelectAction(2, 1);
        Session.PickAction(1, 2);
        Session.PickAction(5, 1);
    }

    public override string Name => "Timeline/Labels";
}

/// <summary>A labelled actor gone and selected: the Inspector still says who the character is.</summary>
internal sealed class TimelineWithAMissingActorsLabel : TimelineWithActors
{
    public TimelineWithAMissingActorsLabel()
    {
        Session.Label(5, "Landlord");
        GposeCharacters.Everyone.RemoveAt(4);
        Session.SelectRow(5);
    }

    public override string Name => "Timeline/Labels, an actor missing";
}

/// <summary>The Target list open on actors with labels, one with characters ImGui would hide.</summary>
internal sealed class TimelineSearchingLabels : TimelineSearchingTargets
{
    public TimelineSearchingLabels()
    {
        Session.Label(1, "Lead");
        Session.Label(3, "Guard ##2");
        Session.Edit(
            4,
            Session.Rows.Find(4)!.Schedule.Actor with
            {
                Targets = new([new ChangePoint<ActorTarget>(1.0, new TargetRow(3))]),
            }
        );
    }

    public override string Name => "Timeline/Labels, searching targets";
}

/// <summary>The menu on an actor's name, opened by the mouse.</summary>
internal class TimelineWithANameMenu : TimelineWithActors
{
    // On the first actor's name in the picture.
    private static readonly Vector2 Actor = new(110f, 215f);

    public TimelineWithANameMenu()
    {
        Session.Label(1, "Lead");
        Session.Label(2, "Partner");
    }

    public override string Name => "Timeline/Labels, the menu";

    protected int Frame { get; private set; }

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        var io = ImGui.GetIO();
        if (Frame == 0)
            io.AddMousePosEvent(Actor.X, Actor.Y);
        if (Frame is 1 or 2)
            io.AddMouseButtonEvent(1, Frame == 1);
        Frame++;
        base.Draw(origin, size, dt);
    }
}

/// <summary>The prompt for a label, opened from the menu and holding the label there is.</summary>
internal class TimelineRenamingAnActor : TimelineWithANameMenu
{
    // On the menu's Rename in the picture.
    private static readonly Vector2 Rename = new(135f, 230f);

    public override string Name => "Timeline/Labels, the prompt";

    public override int Settling => 16;

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        if (Frame >= 4)
            Click(Frame - 4, Rename);
        base.Draw(origin, size, dt);
    }
}

/// <summary>The same with another actor's label typed in another case.</summary>
internal sealed class TimelineWithARefusedLabel : TimelineRenamingAnActor
{
    public override string Name => "Timeline/Labels, a refused one";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        if (Frame == 9)
            foreach (var letter in "partner")
                ImGui.GetIO().AddInputCharacter(letter);
        base.Draw(origin, size, dt);
    }
}

/// <summary>Twenty actors of whom three are missing: one with no flags, and two with long names and a target, one of them folded.</summary>
internal sealed class TimelineWithProblems : TimelineWithActors
{
    // From the last, so that taking one out leaves the others' places.
    private static readonly int[] Missing = [6, 4, 2];

    public TimelineWithProblems()
        : base(20, new Staging(HomeOf, Called, Ground.Hill, 16f), TargetsOf)
    {
        foreach (var i in Missing)
            GposeCharacters.Everyone.RemoveAt(i);
        Fold(7);
        Session.SelectRow(1);
    }

    public override string Name => "Timeline/Twenty actors, three missing";

    private static string Called(int i) =>
        i switch
        {
            4 => "Wilhelmina Featherstone",
            6 => "Bartholomew Quickwater",
            _ => NameOf(i),
        };

    private static ChangePoints<ActorTarget> TargetsOf(int i) =>
        i is 4 or 6 ? new([new ChangePoint<ActorTarget>(3.0, ActorTarget.Camera)]) : ChangePoints<ActorTarget>.None;
}

internal class TimelineWorld : TimelineWithActors
{
    public TimelineWorld() => Session.SelectAction(1, 1);

    public override string Name => "Timeline world/A move selected";

    protected override bool ShowsWindow => false;
}

internal sealed class TimelineWorldWithAnEmote : TimelineWorld
{
    public TimelineWorldWithAnEmote() => Session.SelectAction(1, 2);

    public override string Name => "Timeline world/An emote selected";
}

internal sealed class TimelineWorldWithAStart : TimelineWorld
{
    public TimelineWorldWithAStart() => Session.SelectRow(1);

    public override string Name => "Timeline world/An actor selected";
}

internal sealed class TimelineWorldWithTwenty : TimelineWithActors
{
    public TimelineWorldWithTwenty()
        : base(20) => Session.SelectAction(1, 1);

    public override string Name => "Timeline world/Twenty actors";

    protected override bool ShowsWindow => false;
}

/// <summary>The Speed field of the move that ends the timeline dragged down and still held: the rows keep their scale, and the move runs off the right.</summary>
internal sealed class TimelineDraggingTheLastMovesSpeed : TimelineDraggingTimes
{
    public TimelineDraggingTheLastMovesSpeed()
    {
        // An empty playlist, so that the move is what ends the timeline.
        FakeGame.Enter(Game, CameraMode.Editing);
        Game.State.NewPlaylist("Second unit");
        FakeGame.Enter(Game, CameraMode.View);
        Session.SelectAction(2, 2);
    }

    public override string Name => "Timeline/Dragging a field, the last move's speed";

    // Clear of the fields the last stories pressed, or this press would be a double-click.
    protected override Vector2 Field => new(870f, 405f);

    protected override float By => -50f;
}
