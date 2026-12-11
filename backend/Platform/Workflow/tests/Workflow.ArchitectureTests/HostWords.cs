using System.Text.RegularExpressions;

namespace Workflow.ArchitectureTests;

/// <summary>
/// Finds the words of other systems in a text (docs/WORKFLOW-PLAN.md §9, invariant 10). The engine learns the words
/// of a host only as data — definitions, variables, commands — so its own source holds none of them: not as a type or
/// a member, not in a topic or a permission code, not in a comment.
/// </summary>
internal static partial class HostWords
{
    /// <summary>
    /// The names of the other systems and of their aggregates, in the singular. To cover a new system, add its words
    /// to this list. A plural (Warehouses) and a compound (WarehouseId, sales.orders.v1, ORDER_LINES) are found from
    /// the word itself, in any letter case.
    /// </summary>
    public static readonly string[] Words = ["Sales", "Inventory", "Payment", "Customer", "Order", "Warehouse", "Invoice"];

    /// <summary>
    /// Whole tokens the engine may write although they hold a host word: "order" also means a position — the order of a
    /// transition in a definition, ORDER BY in SQL, the sorting methods of LINQ. Its plural and its compounds (Orders,
    /// OrderId) stay refused. Add a token here only for a word of the engine's own language.
    /// </summary>
    private static readonly HashSet<string> EngineOwnTokens = new(StringComparer.Ordinal)
    {
        "order", "Order", "ORDER", "OrderBy", "OrderByDescending", "OrderDescending",
    };

    /// <summary>Folders under the source root whose files may name a host: worked examples and documents.</summary>
    private static readonly string[] AllowedFolders = ["Examples", "docs"];

    private static readonly HashSet<string> Forms = new(Words.SelectMany(FormsOf), StringComparer.OrdinalIgnoreCase);

    /// <summary>The tokens of <paramref name="text"/> that hold a host word.</summary>
    public static IReadOnlyList<string> In(string text) =>
        [.. Token().Matches(text)
            .Select(token => token.Value)
            .Where(token => !EngineOwnTokens.Contains(token))
            .Where(token => Part().Matches(token).Any(part => Forms.Contains(part.Value)))];

    /// <summary>
    /// False for build output and for a file inside a folder named <c>Examples</c> or <c>docs</c>.
    /// <paramref name="relativePath"/> starts below the source root.
    /// </summary>
    public static bool IsScanned(string relativePath)
    {
        var folders = relativePath.Split('/', '\\')[..^1];
        return !folders.Any(folder =>
            folder.Equals("bin", StringComparison.OrdinalIgnoreCase)
            || folder.Equals("obj", StringComparison.OrdinalIgnoreCase)
            || AllowedFolders.Contains(folder, StringComparer.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> FormsOf(string word)
    {
        yield return word;
        yield return word + "s";
        if (word.EndsWith('y'))
        {
            yield return word[..^1] + "ies";
        }
    }

    /// <summary>A word or an identifier: letters, digits and underscores.</summary>
    [GeneratedRegex("[A-Za-z][A-Za-z0-9_]*")]
    private static partial Regex Token();

    /// <summary>One part of an identifier: SalesOrderId is Sales, Order, Id; ORDER_LINES is ORDER, LINES.</summary>
    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+")]
    private static partial Regex Part();
}
