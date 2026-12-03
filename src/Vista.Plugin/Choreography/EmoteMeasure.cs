namespace Vista.Plugin.Choreography;

/// <summary>How long a version of an emote's opening or main animation was seen to be on an actor, in seconds.</summary>
internal readonly record struct EmoteMeasure(uint Emote, bool Aimed, bool Opening, double Seconds);
