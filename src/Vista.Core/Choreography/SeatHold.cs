namespace Vista.Core.Choreography;

/// <summary>What the game is told a seat holds: the kind's sit, which seats the character, and the number of the pose held, 0 for the sit's own loop.</summary>
public readonly record struct SeatHold(GameEmote Sit, int Pose);
