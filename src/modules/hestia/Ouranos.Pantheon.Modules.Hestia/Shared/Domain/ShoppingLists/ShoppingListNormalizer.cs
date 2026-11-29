using System.Text.RegularExpressions;

namespace Ouranos.Pantheon.Modules.Hestia.Shared.Domain.ShoppingLists;

public static class ShoppingListNormalizer
{
    private static readonly Regex WhitespaceRun = new(@"\s+", RegexOptions.Compiled);
    private static readonly string[] EsPluralEndings =
    [
        "oes",
        "ches",
        "shes",
        "sses",
        "xes",
        "zes",
    ];

    public static string Normalize(string value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        return WhitespaceRun.Replace(trimmed, " ").ToLowerInvariant();
    }

    /// <summary>
    /// Identifies an ingredient regardless of plural ("eggs" and "egg"), so lines merge and keep their
    /// checked state and category when a recipe's wording changes.
    /// </summary>
    public static string NameKey(string name)
    {
        var normalized = Normalize(name);
        var lastSpace = normalized.LastIndexOf(' ');
        return normalized[..(lastSpace + 1)] + Singular(normalized[(lastSpace + 1)..]);
    }

    public static string RecipeLineKey(string nameKey, string measureKey)
    {
        return $"recipe:{nameKey}|{measureKey}";
    }

    public static string ManualLineKey(Guid manualItemId)
    {
        return $"manual:{manualItemId}";
    }

    // Suffix rules only. The result is a key, not a word: a singular is rewritten where that is
    // what makes it meet its plural ("leaf" and "leaves" share "leave", "cookie" and "cookies"
    // share "cooky"), and a wrong guess still matches itself.
    private static string Singular(string word)
    {
        if (word.Length <= 3 || word.EndsWith("ss", StringComparison.Ordinal))
        {
            return word;
        }

        if (word.EndsWith('f'))
        {
            return word[..^1] + "ve";
        }

        if (word.EndsWith("ie", StringComparison.Ordinal))
        {
            return word[..^2] + "y";
        }

        if (word.Length > 4 && word.EndsWith("ies", StringComparison.Ordinal))
        {
            return word[..^3] + "y";
        }

        if (EsPluralEndings.Any(ending => word.EndsWith(ending, StringComparison.Ordinal)))
        {
            return word[..^2];
        }

        return word.EndsWith('s') ? word[..^1] : word;
    }
}
