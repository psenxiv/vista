using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>The timeline's colours and the actors' in the world, other than each actor's own, as ImGui ABGR.</summary>
internal static class ActionColours
{
    /// <summary>A shot of the playlist.</summary>
    public const uint Shot = 0xFF2C2825;

    /// <summary>The shot at the playhead.</summary>
    public const uint ShotNow = 0xFF4E4843;

    /// <summary>A shot's name, and where shots meet.</summary>
    public const uint ShotText = 0xFFBCB4AC;
    public const uint Cut = 0x30FFFFFF;

    /// <summary>A tick where a shot's camera reaches a point.</summary>
    public const uint PointTick = 0xFFD4CCC4;

    /// <summary>How much of its actor's colour the selected row is filled with.</summary>
    private const float SelectedShare = 0.2f;

    /// <summary>The row under the mouse, and the line between an actor's rows of flags.</summary>
    public const uint HoveredRow = 0x0FFFFFFF;
    public const uint RowLine = 0x12FFFFFF;

    /// <summary>The firmer line between two actors, full width.</summary>
    public const uint ActorLine = 0x3CFFFFFF;

    /// <summary>How much of its actor's colour a row of flags is drawn in, before the flags' own share.</summary>
    public const float FlagTone = 0.7f;

    /// <summary>What's written on a solid block.</summary>
    public const uint Text = 0xFF181412;

    /// <summary>The selected action's outline.</summary>
    public const uint Outline = 0xFFFFFFFF;

    /// <summary>Behind a mark's number.</summary>
    public const uint MarkInside = 0xFF141210;

    /// <summary>The ring in the world of a character with no actions.</summary>
    public const uint NobodysRing = 0x90FFFFFF;

    /// <summary>The ring in the world of a character with no actions, selected.</summary>
    public const uint NobodySelected = 0xFFFFFFFF;

    /// <summary>The selected row of an actor whose colour is <paramref name="actor"/>.</summary>
    public static uint SelectedRow(uint actor) => UiColours.Faded(actor, SelectedShare);
}
