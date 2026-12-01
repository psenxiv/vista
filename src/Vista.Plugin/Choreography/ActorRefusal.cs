#if DEBUG
namespace Vista.Plugin.Choreography;

/// <summary>Why nothing may be written to an actor, with the value found there if that says more, and whether it's gone for good rather than for now.</summary>
internal readonly record struct ActorRefusal(string What, bool Gone, uint? Value = null)
{
    /// <summary>The reason as text, put together only when it's asked for.</summary>
    public string Why => Value is { } value ? $"{What} {value:X}" : What;
}
#endif
