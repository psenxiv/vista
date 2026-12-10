using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace Vista.Plugin.Choreography;

/// <summary>Where a held actor looks: its targets, saved before the first write and put back, and the point its head and eyes turn to.</summary>
internal sealed unsafe class PuppetGaze(GposeCharacter target)
{
    // True while the head and eyes are pointed at a point.
    private bool lookingAtPoint;

    // True once the targets or look-at have been written since the last put-back.
    private bool gazing;

    // The targets before the first write to them, or null while none was made.
    private GazeMemory? saved;

    /// <summary>Points the actor's targets and look-at where <paramref name="gaze"/> says, saving them as they were before the first write; with none, puts back whatever was written.</summary>
    public void Look(Character* character, GazeOrder? gaze)
    {
        if (gaze is not { } order)
        {
            PutBack(character);
            return;
        }

        saved ??= ActorGaze.Read(character);

        if (order.Point is null && lookingAtPoint)
        {
            ActorGaze.LookAway(character);
            lookingAtPoint = false;
        }

        gazing = true;
        ActorGaze.Target(character, order.Character ?? GposeCharacters.NoEntity);
        if (order.Point is { } point)
        {
            ActorGaze.Look(character, point);
            lookingAtPoint = true;
        }
    }

    /// <summary>Turns the head and eyes back from any point they looked at and puts the targets back as they were before the first write, once they've been written.</summary>
    public void PutBack(Character* character)
    {
        if (!gazing || saved is not { } was)
            return;
        if (lookingAtPoint)
            ActorGaze.LookAway(character);
        ActorGaze.PutBack(character, was);
        (lookingAtPoint, gazing) = (false, false);
        Plugin.Log.Information("[actors] index {Index}'s targets and look-at put back", target.Index);
    }
}
