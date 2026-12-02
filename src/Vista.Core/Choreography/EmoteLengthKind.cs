namespace Vista.Core.Choreography;

/// <summary>The kinds of length an emote can be given, in the order they're offered.</summary>
public enum EmoteLengthKind
{
    /// <summary>A number of runs.</summary>
    Times,

    /// <summary>A number of seconds.</summary>
    Seconds,

    /// <summary>Until the next action, or for ever.</summary>
    Open,
}
