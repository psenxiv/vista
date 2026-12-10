using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace Vista.Plugin.Choreography;

/// <summary>A held actor's expression, shown in the place of the game's own face and handed back.</summary>
internal sealed unsafe class PuppetFace
{
    // True when the next expression wanted is played afresh: on taking hold, and once one has been faded, since the facial slot still names it.
    private bool faceFaded = true;

    /// <summary>True while an expression is shown, from its first frame until the face is handed back.</summary>
    public bool Held { get; private set; }

    /// <summary>Shows <paramref name="face"/> whenever the facial slot doesn't, or with none hands back the face shown last.</summary>
    public void Show(Character* character, GameExpression? face)
    {
        if (face is not null)
        {
            if (faceFaded || !ActorFace.Shows(character, face.Timeline))
                ActorFace.Show(character, face.Timeline);
            if (ActorFace.Has(character))
                (Held, faceFaded) = (true, false);
        }
        else
            Release(character);
    }

    /// <summary>Hands back the face, fading the expression shown, while one is.</summary>
    public void Release(Character* character)
    {
        if (!Held)
            return;
        ActorFace.Release(character);
        Held = false;
        faceFaded = true;
    }
}
