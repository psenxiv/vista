using Lumina.Excel.Sheets;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Every facial expression the game has, by name.</summary>
internal sealed class ExpressionCatalogue
{
    private readonly Catalogue<GameExpression> expressions;

    /// <summary>Reads the game's expressions.</summary>
    public ExpressionCatalogue() =>
        expressions = new Catalogue<GameExpression>(
            Plugin
                .Data.GetExcelSheet<Emote>()
                .OrderBy(row => row.RowId)
                .Where(row => EmoteCatalogue.KeyOf(row) is { } key && EmoteRules.IsExpression(key))
                .Select(row => new GameExpression(
                    row.RowId,
                    row.Name.ExtractText(),
                    (ushort)row.ActionTimeline[0].RowId
                ))
                .Where(expression => expression.Name.Length > 0),
            expression => expression.Id,
            expression => expression.Name
        );

    /// <summary>The expressions whose names contain <paramref name="text"/>, ignoring case, the best matches first and then by name.</summary>
    public IReadOnlyList<GameExpression> Search(string text) => expressions.Search(text);

    /// <summary>The expression with <paramref name="id"/>, if there is one.</summary>
    public GameExpression? Find(uint id) => expressions.Find(id);
}
