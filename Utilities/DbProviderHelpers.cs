using Microsoft.EntityFrameworkCore;

namespace PublicTicketSystem.Utilities;

public static class DbProviderHelpers
{
    public static bool IsSqlite(DbContext db) => db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;

    public static IQueryable<T> WhereContainsCaseInsensitive<T>(this IQueryable<T> source, string? term, params System.Linq.Expressions.Expression<Func<T, string?>>[] selectors)
    {
        var q = (term ?? string.Empty).Trim().ToLower();
        if (string.IsNullOrWhiteSpace(q))
            return source;

        return source.Where(item => selectors.Any(selector => (selector.Compile().Invoke(item) ?? string.Empty).ToLower().Contains(q)));
    }
}
