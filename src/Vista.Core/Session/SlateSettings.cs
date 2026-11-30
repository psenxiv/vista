namespace Vista.Core.Session;

/// <summary>Which slates run, the count-in in seconds, how long a flash lasts, and whether there are chimes. The default is all off.</summary>
public readonly record struct SlateSettings(bool Start, int CountIn, bool End, int FlashMilliseconds, bool Chimes);
