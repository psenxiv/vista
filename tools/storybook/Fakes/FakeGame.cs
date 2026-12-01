using System.Reflection;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Plugin;
using Vista.Plugin.Session;

namespace Storybook.Fakes;

/// <summary>Game sessions for stories, with the demo scene open.</summary>
internal static class FakeGame
{
    private const string DemoPrefix = "Vista.Demo.";

    /// <summary>A session in <paramref name="mode"/>, entered as the plugin would only with a camera.</summary>
    public static GameSession In(CameraMode mode)
    {
        var game = new GameSession(new Configuration(), null!);
        game.State.LoadScene(Demo());
        Enter(game, mode);
        return game;
    }

    /// <summary>Changes the session's mode.</summary>
    public static void Enter(GameSession game, CameraMode mode) =>
        typeof(SessionState).GetProperty(nameof(SessionState.Mode))!.SetValue(game.State, mode);

    private static Scene Demo()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames().First(n => n.StartsWith(DemoPrefix, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return SceneJson.Read(reader.ReadToEnd());
    }
}
