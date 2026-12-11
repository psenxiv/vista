using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Tracks;
using Vista.Plugin.Editor;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Choreography;

/// <summary>Draws the characters' markers and the rows' paths, starts, marks and emotes, and finds which is under the mouse; with a row selected the others are greyed.</summary>
internal sealed class ChoreographyOverlay(ChoreographySession choreography)
{
    private const float MarkRadius = 0.3f;
    private const float MarkArrow = 0.7f;

    // How strongly the selected sitting flag's line from the mark to its seat is drawn.
    private const float SeatLine = 0.5f;

    // Twenty actors' marks add up, so those that aren't selected are rougher.
    private const int SelectedSides = 24;
    private const int OtherSides = 8;

    // The flag where an actor starts: how tall its pole is in yalms, and the rest in pixels.
    private const float PoleHeight = 1.5f;
    private const float FlagLength = 20f;
    private const float FlagHeight = 14f;
    private const float PoleFoot = 3.5f;
    private const float PoleThickness = 4f;

    // A mark's badge is on it, and an emote's beside the mark it happens at, with its name under it.
    private const float BadgeRadius = 9.5f;
    private const float BadgeText = 14f;
    private const float EmoteRadius = 14.25f;
    private const float EmoteIcon = 16.5f;
    private const float NameText = 19.5f;
    private const float NameGap = 16.5f;

    // How strongly paths are drawn with no row selected, the rings of characters that aren't, and the selected actor's line to their target.
    private const float UnselectedPath = 0.4f;
    private const float OtherRing = 0.7f;
    private const float TargetLine = 0.5f;

    private static readonly string EmoteGlyph = FontAwesomeIcon.Smile.ToIconString();
    private static readonly string ChairGlyph = FontAwesomeIcon.Chair.ToIconString();

    private readonly List<ActorMarker> markers = [];
    private readonly List<ActorHit> targets = [];

    /// <summary>Draws every listed row, the selected one over the rest, and every character's marker.</summary>
    public void Draw(EditorView view)
    {
        markers.Clear();
        targets.Clear();
        var list = ImGui.GetBackgroundDrawList();
        var selected = choreography.Rows.Selected;
        foreach (var row in choreography.Rows.Rows)
            if (row != selected && row.Listed)
                DrawRow(list, view, row, isSelected: false);
        if (selected is { Listed: true })
            DrawRow(list, view, selected, isSelected: true);
        DrawActors(list, view);
    }

    /// <summary>What's under <paramref name="cursor"/>, as last drawn.</summary>
    public ActorHit? Nearest(Vector2 cursor) =>
        ActorMarkerHitTest.Nearest(markers, choreography.Rows.Selected?.Id, cursor, EditorLayer.HitRadius) is { } index
            ? targets[index]
            : null;

    private void DrawActors(ImDrawListPtr list, EditorView view)
    {
        var selected = choreography.SelectedActor;
        foreach (var (actor, feet) in choreography.Actors)
        {
            var at = view.ToScreenBeyondNear(feet);
            var target = new ActorHit(actor, null, null);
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
            return strong ? ActionColours.NobodySelected : ActionColours.NobodysRing;
        return UiColours.Faded(ActorColours.Of(row), strong ? 1f : OtherRing);
    }

    /// <summary>A row's start, its path over the ground through its marks, a numbered ring at each, a badge for each emote and an arrow for each rotation, with the selected one's in the selection's colour.</summary>
    private void DrawRow(ImDrawListPtr list, EditorView view, ActorRow row, bool isSelected)
    {
        var own = ActorColours.Of(row.Id);
        var colour =
            isSelected ? own
            : choreography.Rows.Selected is null ? UiColours.Faded(own, UnselectedPath)
            : EditorColours.OtherMarkerRing;
        var thickness = isSelected ? Overlay.SelectedLineThickness : Overlay.LineThickness;
        var selected = isSelected ? choreography.Rows.SelectedAction : null;
        var actions = row.Schedule.Actor.Actions;
        var at = row.Schedule.Actor.Position;
        if (isSelected)
        {
            DrawTargetLine(list, view, row, own);
            DrawSeat(list, view, row, own);
        }

        DrawStart(list, view, row, at, isSelected && selected is null, colour);
        var mark = 0;
        var emotes = 0f;
        for (var i = 0; i < actions.Count; i++)
        {
            var target = new ActorHit(null, row.Id, i);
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
                (var along, emotes) = EmoteBadges.Next(emotes, WidthOf(name), ImGuiHelpers.GlobalScale);
                var place = there + new Vector2(along, 0f);
                DrawEmote(
                    list,
                    place,
                    name,
                    there.X + Layout.Scaled(EmoteBadges.ClearOfCharacter),
                    markColour,
                    thickness
                );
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

    /// <summary>The selected sitting flag's chair as a chair badge, with a faint line to the actor's mark where it first shows.</summary>
    private void DrawSeat(ImDrawListPtr list, EditorView view, ActorRow row, uint colour)
    {
        if (choreography.SeatOf(row) is not { } seat)
            return;
        Overlay.DrawEdge(list, view, seat.Mark, seat.Point, UiColours.Faded(colour, SeatLine), Overlay.LineThickness);
        if (view.ToScreenBeyondNear(seat.Point) is { } centre)
            DrawBadge(
                list,
                centre,
                EmoteRadius,
                UiBuilder.IconFont,
                EmoteIcon,
                ChairGlyph,
                EditorColours.Selected,
                Overlay.SelectedLineThickness
            );
    }

    /// <summary>A faint dashed arrow from where the row's actor is at the playhead to where their target is, if they have one with a place.</summary>
    private void DrawTargetLine(ImDrawListPtr list, EditorView view, ActorRow row, uint colour)
    {
        var time = choreography.Playhead;
        if (PlaceOf(row.Schedule.TargetAt(time), time) is { } place)
            Overlay.DrawArrow(
                list,
                view,
                row.Schedule.At(time).Position,
                place,
                UiColours.Faded(colour, TargetLine),
                Overlay.LineThickness
            );
    }

    /// <summary>Where a target is at <paramref name="time"/>: another row's actor where their schedule has them, a character where they're seen to stand, or null.</summary>
    private Vector3? PlaceOf(ActorTarget? target, double time)
    {
        if (target is TargetRow { Row: var id })
            return choreography.Rows.Find(id)?.Schedule.At(time).Position;
        if (target is TargetCharacter { Who: var who })
            foreach (var (actor, feet) in choreography.Actors)
                if (actor.Who().Resembles(who))
                    return feet;
        return null;
    }

    /// <summary>A flag where a row starts, with a ring on the ground at its foot, which can be clicked at its foot or on the flag.</summary>
    private void DrawStart(ImDrawListPtr list, EditorView view, ActorRow row, Vector3 at, bool selected, uint colour)
    {
        var target = new ActorHit(null, row.Id, null);
        var shown = selected ? EditorColours.Selected : colour;
        if (
            view.ToScreenBeyondNear(at) is not { } foot
            || view.ToScreenBeyondNear(at + (Vector3.UnitY * PoleHeight)) is not { } top
        )
            return;
        var (length, height) = (Layout.Scaled(FlagLength), Layout.Scaled(FlagHeight));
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
        var at = new Vector2(MathF.Max(centre.X - (WidthOf(name) / 2f), left), centre.Y + Layout.Scaled(NameGap));
        list.AddText(ImGui.GetFont(), Layout.Scaled(NameText), at + Vector2.One, EditorColours.GuideShadow, name);
        list.AddText(ImGui.GetFont(), Layout.Scaled(NameText), at, colour, name);
    }

    /// <summary>How wide an emote's name is, as it's drawn.</summary>
    private static float WidthOf(string name) => RowText.SizeAt(ImGui.GetFont(), Layout.Scaled(NameText), name).X;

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
        var radius = Layout.Scaled(radiusPixels);
        list.AddCircleFilled(centre, radius, EditorColours.Marker);
        list.AddCircle(centre, radius, colour, 0, thickness);
        var scaled = Layout.Scaled(height);
        var size = RowText.SizeAt(font, scaled, text);
        list.AddText(font, scaled, centre - (size / 2f), colour, text);
    }

    private void Add(ActorMarker marker, ActorHit target)
    {
        markers.Add(marker);
        targets.Add(target);
    }
}
