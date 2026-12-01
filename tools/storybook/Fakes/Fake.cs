using System.Reflection;

namespace Storybook.Fakes;

/// <summary>An interface whose members do nothing and return nothing, but for those given.</summary>
public class Fake : DispatchProxy
{
    private readonly Dictionary<string, Func<object?[], object?>> members = [];

    /// <summary>A <typeparamref name="T"/> whose member <c>name</c> returns what its function does.</summary>
    public static T Of<T>(params (string Name, Func<object?[], object?> Returns)[] members)
        where T : class
    {
        var made = Create<T, Fake>();
        foreach (var (name, returns) in members)
            ((Fake)(object)made).members[name] = returns;
        return made;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (members.TryGetValue(method!.Name, out var returns))
            return returns(args ?? []);
        var type = method.ReturnType;
        if (type.IsInterface && !type.IsGenericTypeDefinition)
            return typeof(Fake)
                .GetMethod(nameof(Of))!
                .MakeGenericMethod(type)
                .Invoke(null, [Array.CreateInstance(typeof((string, Func<object?[], object?>)), 0)]);
        return type == typeof(void) || !type.IsValueType ? null : Activator.CreateInstance(type);
    }
}
