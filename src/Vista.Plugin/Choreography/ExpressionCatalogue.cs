using Lumina.Excel.Sheets;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Every facial expression the game has, by name.</summary>
internal sealed class ExpressionCatalogue
{
    private readonly Dictionary<uint, GameExpression> byId;
    private readonly GameExpression[] byName;
    private string searched = string.Empty;
    private IReadOnlyList<GameExpression> found;

    /// <summary>Reads the game's expressions.</summary>
    public ExpressionCatalogue()
    {
        byName =
        [
            .. Plugin
                .Data.GetExcelSheet<Emote>()
                .Where(row => EmoteCatalogue.KeyOf(row) is { } key && EmoteRules.IsExpression(key))
                .Select(row => new GameExpression(
                    row.RowId,
                    row.Name.ExtractText(),
                    (ushort)row.ActionTimeline[0].RowId
                ))
                .Where(expression => expression.Name.Length > 0)
                .OrderBy(expression => expression.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
        byId = byName.ToDictionary(expression => expression.Id);
        found = byName;
    }

    /// <summary>The expressions whose names contain <paramref name="text"/>, ignoring case, the best matches first and then by name.</summary>
    public IReadOnlyList<GameExpression> Search(string text)
    {
        if (text != searched)
            found = EmoteSearch.Of(byName, expression => expression.Name, text);
        searched = text;
        return found;
    }

    /// <summary>The expression with <paramref name="id"/>, if there is one.</summary>
    public GameExpression? Find(uint id) => byId.GetValueOrDefault(id);
}
