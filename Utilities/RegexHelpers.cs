using System.Text.RegularExpressions;

namespace PublicTicketSystem.Utilities;

internal static partial class RegexHelpers
{
    // GeneratedRegex attribute produces an optimized regex implementation at compile-time.
    [GeneratedRegex("(password=)([^;]+)", RegexOptions.IgnoreCase)]
    public static partial Regex PasswordMaskRegex();

    // Matches a single outer <p>...</p> wrapper (captures inner content) and ignores newlines
    [GeneratedRegex("^\\s*<p>(.*?)</p>\\s*$", RegexOptions.Singleline)]
    public static partial Regex OuterParagraphRegex();

    // Matches any HTML tag
    [GeneratedRegex("<.*?>", RegexOptions.Singleline)]
    public static partial Regex HtmlTagRegex();
}
