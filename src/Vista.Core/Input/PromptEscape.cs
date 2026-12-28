namespace Vista.Core.Input;

/// <summary>Tells when Escape cancels a prompt: the press a focused text field gets, or the key going down when none is focused.</summary>
public sealed class PromptEscape
{
    private readonly PressEdge edge = new();

    /// <summary>Reads Escape, true when it cancels; call every frame the prompt is drawn, with <paramref name="typed"/> the press the focused field got.</summary>
    public bool Read(bool down, bool opening, bool typing, bool typed)
    {
        var pressed = edge.Read(down, listening: !opening && !typing);
        return typing ? typed : pressed;
    }
}
