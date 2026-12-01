using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin;
using Storybook.Fakes;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Storybook.Stories;

/// <summary>The Timeline over the world as it draws it.</summary>
internal abstract class TimelineStory : Story
{
    private const int FirstIndex = 201;
    private const ushort HomeWorld = 74;

    // The made-up characters' races, as the game numbers them: Midlander and Elezen men and women, and a Lalafell.
    private static readonly int[] Races = [101, 201, 501, 601, 1101];

    private readonly TimelineWindow window;
    private readonly PointGizmo gizmo = new();
    private readonly World world;

    protected TimelineStory(int characters, Func<TimelineStory, int, ActorAction[]> actions)
    {
        var folder = Directory.CreateTempSubdirectory("storybook");
        Services.Set(Fake.Of<IDalamudPluginInterface>(("get_ConfigDirectory", _ => folder)));
        GposeCharacters.Everyone.Clear();
        for (var i = 0; i < characters; i++)
            Join(i);
        Game = FakeGame.In(CameraMode.View);
        Session = new ChoreographySession(Game, new Faults(() => Game.State.Mode));
        window = new TimelineWindow(Game, Session, gizmo);
        world = new World(Session, gizmo);

        var entries = Enumerable.Range(0, characters).Select(i => Entry(i, actions(this, i)));
        var listed = entries.Where(entry => entry.Actor.Actions.Count > 0).ToList();
        File.WriteAllText(Path.Combine(folder.FullName, "choreography.json"), ChoreographyJson.Write(listed));
        window.OnOpen();
        Session.Drag(8.2);
    }

    protected GameSession Game { get; }

    /// <summary>Whether the Timeline itself is drawn, over the world.</summary>
    protected virtual bool ShowsWindow => true;

    protected ChoreographySession Session { get; }

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Session.Watch();
        Session.MoveOn(null, dt);
        Session.Place();
        world.Draw(origin, size);
        if (!ShowsWindow)
            return;
        var at = origin + new Vector2(20f, size.Y - 490f);
        Show(window, Vector2.Max(at, origin + new Vector2(20f)), new Vector2(MathF.Min(size.X - 40f, 980f), 460f));
    }

    public override void Press(char key, bool ctrl)
    {
        if (key == ' ' && ctrl)
            Session.Restart();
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
        new(start, Session.Emotes.Search(emote).First(e => e.Name == emote).Id, length, facing);

    private static string NameOf(int i)
    {
        string[] names = ["Mira Vale", "Tomas Reed", "Old Guard", "Bard", "Innkeep", "Lina"];
        return i < names.Length ? names[i] : $"Villager {i - names.Length + 1}";
    }

    protected static void Join(int i)
    {
        GposeCharacters.Everyone.Add(
            new GposeCharacter(FirstIndex + i, NameOf(i), ObjectKind.Pc, (ulong)i, 0)
            {
                NameBytes = [],
                WorldId = HomeWorld,
            }
        );
        GposeCharacters.Places[FirstIndex + i] = (HomeOf(i), 0f);
    }

    private static Vector3 HomeOf(int i) => new(-9f + (i % 8 * 2.6f), 0f, -6f + (i / 8 * 2.5f));

    private static ActorEntry Entry(int i, ActorAction[] actions) =>
        new(
            i + 1,
            new ActorCharacter(
                NameOf(i),
                HomeWorld,
                CharacterKind.Player,
                Races[i % Races.Length],
                FirstIndex + i,
                Services.Territory
            ),
            new Actor(HomeOf(i), 0f, actions)
        );
}

internal class TimelineWithActors : TimelineStory
{
    private static readonly EmoteLength Once = new EmoteLength.Times(1);
    private static readonly EmoteLength Open = new EmoteLength.Open();

    public TimelineWithActors()
        : this(6) { }

    protected TimelineWithActors(int characters)
        : base(characters, (story, i) => Cast((TimelineWithActors)story, i)) { }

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

internal sealed class TimelineWithAnActorSelected : TimelineWithActors
{
    public TimelineWithAnActorSelected() => Session.SelectRow(4);

    public override string Name => "Timeline/An actor selected";
}

internal sealed class TimelineWithTwentyActors : TimelineWithActors
{
    public TimelineWithTwentyActors()
        : base(20) => Session.SelectAction(1, 1);

    public override string Name => "Timeline/Twenty actors";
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
