using System.Reflection;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Storybook.Fakes;

/// <summary>The plugin's services with no game behind them.</summary>
internal static class Services
{
    /// <summary>Puts a fake in the place of each service the windows use.</summary>
    public static void Install()
    {
        Set(
            Fake.Of<IClientState>(
                ("get_IsLoggedIn", _ => true),
                ("get_IsGPosing", _ => InGpose),
                ("get_TerritoryType", _ => Territory)
            )
        );
        Set<IDataManager>(new FakeData());
        Set(Fake.Of<IPluginLog>(("Error", Report), ("Warning", Report)));
        Set(Fake.Of<IObjectTable>());
        Set(Fake.Of<IFramework>());
        Set(Fake.Of<IKeyState>());
        Set(Fake.Of<ICondition>());
        Set(Fake.Of<INotificationManager>());
        var config = Directory.CreateTempSubdirectory("storybook");
        Set(Fake.Of<IDalamudPluginInterface>(("get_ConfigDirectory", _ => config)));
    }

    /// <summary>The territory the game says it's in.</summary>
    public const uint Territory = 132;

    /// <summary>Whether the game says it's in GPose.</summary>
    public static bool InGpose { get; set; } = true;

    /// <summary>Puts <paramref name="service"/> in the place of the plugin's service of its kind, when it has one.</summary>
    public static void Set<T>(T service)
        where T : class
    {
        var all = typeof(Vista.Plugin.Plugin).GetProperties(BindingFlags.Static | BindingFlags.NonPublic);
        all.FirstOrDefault(property => property.PropertyType == typeof(T))?.SetValue(null, service);
    }

    private static object? Report(object?[] args)
    {
        Console.Error.WriteLine(
            string.Join(" ", args.Select(arg => arg is object[] many ? string.Join(", ", many) : arg))
        );
        return null;
    }
}
