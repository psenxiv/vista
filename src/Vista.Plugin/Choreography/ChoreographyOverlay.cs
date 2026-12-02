#if DEBUG
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Tracks;
using Vista.Plugin.Editor;

namespace Vista.Plugin.Choreography;

/// <summary>Draws the characters' markers and the rows' paths, starts, marks and emotes, and finds which is under the mouse; with a row selected the others are greyed.</summary>
internal sealed class ChoreographyOverlay(ChoreographySession choreography)
{
    private const float MarkRadius = 0.3f;
    private const float MarkArrow = 0.7f;

    // Twenty actors' marks add up, so those that aren't selected are rougher.
    private const int SelectedSides = 24;
    private const int OtherSides = 8;

    // The flag where an actor starts: how tall its pole is in yalms, and the rest in pixels.
    private const float PoleHeight = 1.5f;
    private const float FlagLength = 20f;
    private const float FlagHeight = 14f;
    private const float PoleFoot = 3.5f;
    private const float PoleThickness = 4f;

    // A mark's badge is on it, and an emote's beside the mark it happens at and clear of a character there, or beside the emote before it, with its name under it.
    private const float BadgeRadius = 9.5f;
    private const float BadgeText = 14f;
    private const float EmoteRadius = 14.25f;
    private const float EmoteIcon = 16.5f;
    private const float FirstEmote = 38f;
    private const float EmoteEvery = 34f;
    private const float NameText = 19.5f;
    private const float NameGap = 16.5f;
    private const float BetweenNames = 12f;
    private const float ClearOfCharacter = 22f;

    // A character with no actions, and how strongly paths are drawn with no row selected, and the rings of characters that aren't.
    private const uint NobodysRing = 0x90FFFFFF;
    private const float UnselectedPath = 0.4f;
    private const float OtherRing = 0.7f;

    private static readonly string EmoteGlyph = FontAwesomeIcon.Smile.ToIconString();

    private readonly List<ActorMarker> markers = [];
    private readonly List<ActorTarget> targets = [];

    /// <summary>Draws every listed row, the selected one over the rest, and every character's marker.</summary>
    public void Draw(EditorView view)
    {
        markers.Clear();
        targets.Clear();
        var list = ImGui.GetBackgroundDrawList();
        var selected = choreography.Rows.Selected;
        foreach (var row in choreography.Rows.Rows)
            if (row != selected && row.Listed && choreography.IsHere(row.Id))
                DrawRow(list, view, row, isSelected: false);
        if (selected is { Listed: true } && choreography.IsHere(selected.Id))
            DrawRow(list, view, selected, isSelected: true);
        DrawActors(list, view);
    }

    /// <summary>What's under <paramref name="cursor"/>, as last drawn.</summary>
    public ActorTarget? Nearest(Vector2 cursor) =>
        ActorMarkerHitTest.Nearest(markers, choreography.Rows.Selected?.Id, cursor) is { } index
            ? targets[index]
            : null;

    private void DrawActors(ImDrawListPtr list, EditorView view)
    {
        var selected = choreography.SelectedActor;
        foreach (var (actor, feet) in choreography.Actors)
        {
            var at = view.ToScreenBeyondNear(feet);
            var target = new ActorTarget(actor, null, null);
            Add(new ActorMarker(at, choreography.RowOf(actor), null, IsCharacter: true), target);
            if (at is not { } centre)
                continue;
            var picked = actor == selected;
            var thickness = picked ? Overlay.SelectedLineThickness : Overlay.LineThickness;
            list.AddCircle(centre, Overlay.MarkerRadius, RingOf(actor, picked), 0, thickness);
        }
    }

    private uint RingOf(GposeCharacter actor, bool strong)
    {
        if (choreography.RowOf(actor) is not { } row || choreography.Rows.Find(row) is not { Listed: true })
            return strong ? uint.MaxValue : NobodysRing;
        return ActorColours.Faded(ActorColours.Of(row), strong ? 1f : OtherRing);
    }

    /// <summary>A row's start, its path over the ground through its marks, a numbered ring at each, a badge for each emote and an arrow for each rotation, with the selected one's in the selection's colour.</summary>
    private void DrawRow(ImDrawListPtr list, EditorView view, ActorRow row, bool isSelected)
    {
        var own = ActorColours.Of(row.Id);
        var colour =
            isSelected ? own
            : choreography.Rows.Selected is null ? ActorColours.Faded(own, UnselectedPath)
            : EditorColours.OtherMarkerRing;
        var thickness = isSelected ? Overlay.SelectedLineThickness : Overlay.LineThickness;
        var selected = isSelected ? choreography.Rows.SelectedAction : null;
        var actions = row.Schedule.Actor.Actions;
        var at = row.Schedule.Actor.Position;
        DrawStart(list, view, row, at, isSelected && selected is null, colour);
        var mark = 0;
        var emotes = 0f;
        for (var i = 0; i < actions.Count; i++)
        {
            var target = new ActorTarget(null, row.Id, i);
            var markColour = i == selected ? EditorColours.Selected : colour;
            if (actions[i] is MoveAction move)
            {
                Overlay.DrawEdge(list, view, at, move.Mark, colour, thickness);
                (at, emotes) = (move.Mark, 0f);
                Overlay.DrawRing(
                    list,
                    view,
                    at,
                    MarkRadius,
                    markColour,
                    thickness,
                    isSelected ? SelectedSides : OtherSides
                );
                var place = view.ToScreenBeyondNear(at);
                mark++;
                if (place is { } centre)
                    DrawBadge(
                        list,
                        centre,
                        BadgeRadius,
                        ImGui.GetFont(),
                        BadgeText,
                        mark.ToString(CultureInfo.InvariantCulture),
                        markColour,
                        thickness
                    );
                Add(new ActorMarker(place, row.Id, i, IsCharacter: false), target);
            }
            else if (actions[i] is EmoteAction emote && view.ToScreenBeyondNear(at) is { } there)
            {
                var name = choreography.Emotes.Find(emote.Emote)?.Name ?? string.Empty;
                var width = MathF.Max(WidthOf(name) + Scaled(BetweenNames), Scaled(EmoteEvery));
                // The first is as near as its badge and its name, clear of the mark, allow, and the rest clear of each other's names.
                var first = MathF.Max(Scaled(FirstEmote), Scaled(ClearOfCharacter) + (WidthOf(name) / 2f));
                var place = there + new Vector2(emotes == 0f ? first : emotes + (width / 2f), 0f);
                emotes = MathF.Max(place.X - there.X + (width / 2f), Scaled(ClearOfCharacter) + width);
                DrawEmote(list, place, name, there.X + Scaled(ClearOfCharacter), markColour, thickness);
                Add(new ActorMarker(place, row.Id, i, IsCharacter: false), target);
            }

            if (actions[i].Rotation is { } rotation)
                Overlay.DrawArrow(
                    list,
                    view,
                    new Anchor(at, Turning.YawOf(rotation)),
                    MarkArrow,
                    markColour,
                    thickness
                );
        }
    }

    /// <summary>A flag where a row starts, with a ring on the ground at its foot, which can be clicked at its foot or on the flag.</summary>
    private void DrawStart(ImDrawListPtr list, EditorView view, ActorRow row, Vector3 at, bool selected, uint colour)
    {
        var target = new ActorTarget(null, row.Id, null);
        var shown = selected ? EditorColours.Selected : colour;
        if (
            view.ToScreenBeyondNear(at) is not { } foot
            || view.ToScreenBeyondNear(at + (Vector3.UnitY * PoleHeight)) is not { } top
        )
            return;
        var (length, height) = (Scaled(FlagLength), Scaled(FlagHeight));
        list.AddLine(foot, top, shown, PoleThickness);
        list.AddTriangleFilled(top, top + new Vector2(length, height / 2f), top + new Vector2(0f, height), shown);
        list.AddCircleFilled(foot, PoleFoot, shown);
        var ring = selected ? Overlay.SelectedLineThickness : Overlay.LineThickness;
        Overlay.DrawRing(list, view, at, MarkRadius, shown, ring, selected ? SelectedSides : OtherSides);
        Add(new ActorMarker(foot, row.Id, null, IsCharacter: false), target);
        var middle = top + new Vector2(length / 3f, height / 2f);
        Add(new ActorMarker(middle, row.Id, null, IsCharacter: false), target);
    }

    private static void DrawEmote(
        ImDrawListPtr list,
        Vector2 centre,
        string name,
        float left,
        uint colour,
        float thickness
    )
    {
        DrawBadge(list, centre, EmoteRadius, UiBuilder.IconFont, EmoteIcon, EmoteGlyph, colour, thickness);
        var at = new Vector2(MathF.Max(centre.X - (WidthOf(name) / 2f), left), centre.Y + Scaled(NameGap));
        list.AddText(ImGui.GetFont(), Scaled(NameText), at + Vector2.One, EditorColours.GuideShadow, name);
        list.AddText(ImGui.GetFont(), Scaled(NameText), at, colour, name);
    }

    /// <summary>How wide an emote's name is, as it's drawn.</summary>
    private static float WidthOf(string name) => ImGui.CalcTextSize(name).X * (Scaled(NameText) / ImGui.GetFontSize());

    private static float Scaled(float pixels) => pixels * ImGuiHelpers.GlobalScale;

    private static void DrawBadge(
        ImDrawListPtr list,
        Vector2 centre,
        float radiusPixels,
        ImFontPtr font,
        float height,
        string text,
        uint colour,
        float thickness
    )
    {
        var radius = Scaled(radiusPixels);
        list.AddCircleFilled(centre, radius, EditorColours.Marker);
        list.AddCircle(centre, radius, colour, 0, thickness);
        var scaled = Scaled(height);
        Vector2 size;
        using (ImRaii.PushFont(font))
            size = ImGui.CalcTextSize(text) * (scaled / ImGui.GetFontSize());
        list.AddText(font, scaled, centre - (size / 2f), colour, text);
    }

    private void Add(ActorMarker marker, ActorTarget target)
    {
        markers.Add(marker);
        targets.Add(target);
    }
}
#endif
