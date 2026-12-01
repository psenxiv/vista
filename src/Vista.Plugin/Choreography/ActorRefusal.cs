#if DEBUG
namespace Vista.Plugin.Choreography;

/// <summary>Why nothing may be written to an actor: the <see cref="ActorProblem"/> shown, what it was exactly for the log, with the value found there if that says more, and whether it's gone for good rather than for now.</summary>
internal readonly record struct ActorRefusal(string Problem, string What, bool Gone = false, uint? Value = null)
{
    /// <summary>The exact reason, put together only when it's asked for.</summary>
    public string Why => Value is { } value ? $"{What} {value:X}" : What;
}
#endif
