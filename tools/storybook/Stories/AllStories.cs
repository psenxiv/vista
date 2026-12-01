namespace Storybook.Stories;

/// <summary>Every story there is, found by type.</summary>
internal static class AllStories
{
    /// <summary>The stories by name, each made afresh when it's asked for.</summary>
    public static IReadOnlyList<(string Name, Func<Story> Make)> List { get; } =
    [
        .. typeof(AllStories)
            .Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(Story)) && !type.IsAbstract)
            .Select(type => (Func<Story>)(() => (Story)Activator.CreateInstance(type)!))
            .Select(make => (make().Name, make))
            .OrderBy(story => story.Name, StringComparer.Ordinal),
    ];
}
