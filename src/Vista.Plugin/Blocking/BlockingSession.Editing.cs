#if DEBUG
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Vista.Core.Blocking;
using Vista.Core.Camera;
using Vista.Core.Session;
using Vista.Plugin.Game;

namespace Vista.Plugin.Blocking;

/// <summary>Selecting actors and their orders, and changing the orders.</summary>
internal sealed partial class BlockingSession
{
    /// <summary>True when a row's orders were made in the territory the player is in.</summary>
    public bool IsHere(int row) => cast.Of(row) is { Here: true };

    /// <summary>The selected row's actor, or null with none selected or while they aren't found.</summary>
    public GposeActor? SelectedActor =>
        Rows.Selected is { } row && cast.Of(row.Id) is { Present: true } actor ? actor.Target : null;

    /// <summary>The gait the next move is added with.</summary>
    public Gait NextGait { get; set; }

    /// <summary>The row whose actor is <paramref name="actor"/>, if any.</summary>
    public int? RowOf(GposeActor actor) => cast.RowOf(actor);

    /// <summary>Selects an actor, giving them a row when they have none, or nobody.</summary>
    public void SelectActor(GposeActor? actor)
    {
        if (actor is null)
        {
            Rows.Select(null);
            return;
        }

        if (!Plugin.ClientState.IsGPosing)
            return;
        // A row kept from an earlier GPose may be theirs.
        cast.Match();
        Rows.Select(cast.RowOf(actor) ?? AddRow(actor));
    }

    /// <summary>Selects a row and no order of it, and clears Edit's own selection.</summary>
    public void SelectRow(int row)
    {
        Rows.Select(row);
        ClearPoints();
    }

    /// <summary>Selects a row and an order of it, and clears Edit's own selection.</summary>
    public void SelectOrder(int row, int order)
    {
        Rows.SelectOrder(row, order);
        ClearPoints();
    }

    /// <summary>Gives the selected actor a move to <paramref name="mark"/>, at the playhead.</summary>
    public void AddMove(Vector3 mark) => Add(new MoveOrder(null, mark, NextGait));

    /// <summary>Gives the selected actor an emote, at the playhead.</summary>
    public void AddEmote(GameEmote emote)
    {
        if (Add(new EmoteOrder(null, emote.Id, OrderEditing.StartingLength(emote.Loops))))
            Emotes.Used(emote);
    }

    /// <summary>Gives the selected actor the routine of turns in the place of their orders.</summary>
    public void AddTurnsRoutine()
    {
        if (ReadyForOrders() is not var (row, actor))
            return;
        Rows.Set(row.Id, TurnOrders.For(row.Schedule, Emotes.Bow));
        actor.Asked = true;
    }

    /// <summary>Gives a row the actor an edit made, taking hold of nobody.</summary>
    public void Edit(int row, Actor actor)
    {
        if (CanEdit && IsHere(row))
            Rows.Set(row, actor);
    }

    /// <summary>Deletes the selected order, leaving none selected.</summary>
    public void DeleteSelected()
    {
        if (CanEdit && Rows.Selected is { } row && Rows.SelectedOrder is { } order)
            Rows.Set(row.Id, OrderEditing.Delete(row.Schedule, order), order: -1);
    }

    /// <summary>Changes the selected move between a walk and a run, and the next move added with it; with no move selected, only the next one.</summary>
    public void ToggleGait()
    {
        if (
            !CanEdit
            || Rows.Selected is not { } row
            || Rows.SelectedOrder is not { } order
            || row.Schedule.Actor.Orders[order] is not MoveOrder move
        )
        {
            NextGait = Other(NextGait);
            return;
        }

        NextGait = Other(move.Gait);
        Rows.Set(row.Id, OrderEditing.SetGait(row.Schedule, order, NextGait));
    }

    /// <summary>Moves where a row's orders start from, taking hold of nobody; call each frame while it's dragged.</summary>
    public void MoveStart(int row, Vector3 position, float rotation)
    {
        if (CanEdit && IsHere(row) && Rows.Find(row) is { Listed: true } found)
            Rows.Set(row, OrderEditing.MoveStart(found.Schedule, position, rotation));
    }

    /// <summary>Moves where the selected row's orders start from to the ground under the free camera, facing the way it looks.</summary>
    public void BringStartToCamera()
    {
        if (game.State.Mode != CameraMode.Editing)
            return;
        var camera = game.CameraPosition;
        if (Rows.Selected is { } row && Ground.Below(camera) is { } ground && game.CameraAngles is { } look)
            MoveStart(row.Id, camera with { Y = ground }, OrderGizmo.RotationOf(look.Yaw));
    }

    private static Gait Other(Gait gait) => gait == Gait.Walk ? Gait.Run : Gait.Walk;

    /// <summary>Adds an order for the selected actor at the playhead and selects it. False when nothing was added.</summary>
    private bool Add(Order order)
    {
        if (ReadyForOrders() is not var (row, actor))
            return false;
        // With the playhead at the end, where playing leaves it, an order follows on from the actor's last.
        var at = clock.AtEnd(End) ? row.Schedule.End : Playhead;
        var (added, index) = OrderEditing.Add(row.Schedule, order, at);
        if (index < 0)
            return false;
        Rows.Set(row.Id, added, index);
        actor.Asked = true;
        return true;
    }

    /// <summary>The selected row and its actor when they can be given orders, read first from where they stand when they have none; otherwise null.</summary>
    private (BlockingRow Row, BlockingActor Actor)? ReadyForOrders()
    {
        if (
            !CanEdit
            || Rows.Selected is not { } row
            || cast.Of(row.Id) is not { Present: true, Target: { } target } actor
        )
            return null;
        if (row.Listed)
            return (row, actor);
        if (WhyNotRead(actor, target) is { } why)
        {
            actor.Refuse(why);
            return null;
        }

        return Rows.Find(row.Id) is { } read ? (read, actor) : null;
    }

    /// <summary>Lays a row with no orders out from where its actor stands, with how long their emotes take; why it can't, or null.</summary>
    private string? WhyNotRead(BlockingActor actor, GposeActor target)
    {
        if (cast.HeldByAnother(actor, target))
            return "they're still being let go of";
        if (ActorPuppet.Where(target, out var refusal) is not var (position, rotation))
            return refusal;
        if (!Vectors.IsFinite(position) || !float.IsFinite(rotation))
            return "where they stand isn't a number";
        actor.Lengths ??= EmoteLengths.For(target, Emotes);
        Rows.Relay(actor.Row, actor.Lengths.Runs());
        if (Rows.Find(actor.Row) is { } row)
            Rows.Set(actor.Row, OrderEditing.MoveStart(row.Schedule, position, rotation));
        return null;
    }

    /// <summary>Adds a row with no orders for <paramref name="actor"/>.</summary>
    private int AddRow(GposeActor actor)
    {
        var kind = actor.Kind switch
        {
            ObjectKind.Pc => ActorKind.Player,
            ObjectKind.BattleNpc => ActorKind.BattleNpc,
            _ => ActorKind.EventNpc,
        };
        var who = new CastMember(actor.Name, actor.WorldId, kind, 0, actor.Index, Plugin.ClientState.TerritoryType);
        var id = Rows.Add(who, new ActorSchedule(new Actor(Vector3.Zero, 0f, []), _ => default));
        cast.Add(id, actor);
        return id;
    }

    /// <summary>Clears Edit's selected points and anchor, so that the actor's own gizmo can be drawn.</summary>
    private void ClearPoints()
    {
        var selection = game.State.Selection;
        if (selection.Points.Count > 0 || selection.Anchor is not null)
            selection.Select(null);
    }
}
#endif
