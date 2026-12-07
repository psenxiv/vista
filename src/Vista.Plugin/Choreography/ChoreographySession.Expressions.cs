using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Adding and setting actors' expression flags, and naming expressions.</summary>
internal sealed partial class ChoreographySession
{
    /// <summary>Gives the selected actor <paramref name="expression"/> from the playhead, selecting its flag.</summary>
    public void AddExpression(ActorExpression expression) =>
        AddFlag(FlagLane.Expression, (actor, time) => FlagEditing.AddExpression(actor, time, expression));

    /// <summary>Gives a row's flag another expression, keeping it selected.</summary>
    public void SetExpression(int row, int flag, ActorExpression expression) =>
        SetFlag(
            row,
            new FlagAt(FlagLane.Expression, flag),
            actor => FlagEditing.SetExpression(actor, flag, expression)
        );

    /// <summary>The name an expression is shown by: None for none, and Missing for one the game no longer has.</summary>
    public string ExpressionName(ActorExpression expression) =>
        expression == ActorExpression.None ? NobodyName : Expressions.Find(expression.Emote)?.Name ?? MissingName;
}
