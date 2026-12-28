using Vista.Core.Scenes;

namespace Vista.Core.Choreography;

/// <summary>The labels actors are given on the timeline: which name is shown, and which labels can be used.</summary>
public static class ActorLabels
{
    /// <summary>The longest label, in characters, after trimming.</summary>
    public const int MaxLength = 32;

    /// <summary>Why a label can't be used: another actor on the timeline is shown by that name.</summary>
    public const string NameTaken = "An actor with that name exists.";

    /// <summary>The name shown for an actor: their label, or their default name when they have none.</summary>
    public static string Shown(string? label, string defaultName) => label ?? defaultName;

    /// <summary>The label <paramref name="text"/> gives, trimmed, or null when it's blank.</summary>
    public static string? Of(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Why <paramref name="label"/> can't be an actor's when the timeline's other actors are shown as <paramref name="others"/>, or null; a blank one passes.</summary>
    public static string? Refusal(string label, IEnumerable<string> others) =>
        Of(label) is not { } kept
            ? null
            : SceneNames.TooLongRefusal(kept, MaxLength) ?? (SceneNames.Taken(kept, others) ? NameTaken : null);
}
