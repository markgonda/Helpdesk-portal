using Microsoft.AspNetCore.Mvc.RazorPages;
using PublicTicketSystem.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using PublicTicketSystem.Utilities;
using PublicTicketSystem.Services;
using System.Security.Claims;


namespace PublicTicketSystem.Pages.Admin.Knowledge;

[Authorize(Roles = "Admin,Developer,IT")]
public class IndexModel : PageModel
{
    public sealed record BreakdownRow(string Key, int Count);

    private readonly ApplicationDbContext _db;
    private readonly ISafeDeleteService _safeDelete;
    public IndexModel(ApplicationDbContext db, ISafeDeleteService safeDelete)
    {
        _db = db;
        _safeDelete = safeDelete;
    }

    public List<KnowledgeArticle> Articles { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? Category { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? CreatedByUserId { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTimeOffset? CreatedFromUtc { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTimeOffset? CreatedToUtc { get; set; }

    public List<SelectListItem> CategoryOptions { get; set; } = new();
    public List<SelectListItem> CreatedByOptions { get; set; } = new();
    public Dictionary<string, string> UserDisplayNames { get; set; } = new();

    public int TotalCount { get; set; }
    public int CreatedLast7DaysCount { get; set; }

    // Full unfiltered list (always loaded)
    public List<KnowledgeArticle> AllArticles { get; set; } = new();

    public List<BreakdownRow> CategoryBreakdown { get; set; } = new();
    public List<BreakdownRow> CreatorBreakdown { get; set; } = new();

    

    public async Task OnGetAsync()
    {
        // Quick test: print DB name + schema and fetch only KnowledgeArticles without filters.
        try
        {
            var dbName = _db.Database.ProviderName ?? "unknown";
            var schema = _db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true ? "main" : "ticket_system";
            var searchPath = schema;
            Console.WriteLine($"[INDEX] DB={dbName} schema={schema} search_path={searchPath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"DB truth test failed: {ex.Message}");
        }

        // Load full unfiltered list first (unconditional)
        try { AllArticles = await _db.KnowledgeArticles.AsNoTracking().OrderBy(a => a.Id).ToListAsync(); } catch { AllArticles = new(); }

        // Safely normalize any incoming date filters (never trust input)
        var nowUtc = DateTimeOffset.UtcNow;

        DateTimeOffset? fromUtc = CreatedFromUtc?.ToUniversalTime();
        DateTimeOffset? toUtc = CreatedToUtc?.ToUniversalTime();

        // Clamp future dates to now
        if (fromUtc.HasValue && fromUtc.Value > nowUtc) fromUtc = nowUtc;
        if (toUtc.HasValue && toUtc.Value > nowUtc) toUtc = nowUtc;

        // If both provided but out of order, swap them
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc > toUtc)
        {
            (fromUtc, toUtc) = (toUtc, fromUtc);
        }

        // Write sanitized values back to bound properties
        CreatedFromUtc = fromUtc;
        CreatedToUtc = toUtc;

        // Apply filters last (may result in empty list)
        var filtered = AllArticles.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(Category))
        {
            filtered = filtered.Where(a => string.Equals(a.Category, Category, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(CreatedByUserId))
        {
            filtered = filtered.Where(a => string.Equals(a.CreatedByUserId, CreatedByUserId, StringComparison.Ordinal));
        }
        if (CreatedFromUtc.HasValue)
        {
            filtered = filtered.Where(a => a.CreatedAt >= CreatedFromUtc.Value);
        }
        if (CreatedToUtc.HasValue)
        {
            filtered = filtered.Where(a => a.CreatedAt <= CreatedToUtc.Value);
        }

        Articles = filtered.OrderByDescending(a => a.CreatedAt).ToList();

        // TotalCount should reflect the unfiltered total
        TotalCount = AllArticles.Count;

        // Additional truth-test count log
        try
        {
            var count = await _db.KnowledgeArticles.CountAsync();
            Console.WriteLine($"[INDEX] KnowledgeArticles COUNT={count}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[INDEX] count check failed: {ex.Message}");
        }
    }

    public string GetUserDisplayName(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "(none)";
        return UserDisplayNames != null && UserDisplayNames.TryGetValue(id, out var d) ? d : id;
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (id <= 0) return BadRequest();

        var userId = User?.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        var ctx = new { User = User?.Identity?.Name, UserId = userId, RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(), Path = HttpContext?.Request?.Path.Value, TimeUtc = DateTime.UtcNow };

        var result = await _safeDelete.SafeDeleteArticleAsync(id, userId, ctx);
        TempData["StatusMessage"] = result.Message;
        if (result.Aborted) TempData["DeleteDebug"] = result.Message;

        // Reload the page so it re-queries the DB and renders the updated list. Preserve filters.
        return RedirectToPage("./Index", new { Category = Category, CreatedByUserId = CreatedByUserId, CreatedFromUtc = CreatedFromUtc?.ToString("o"), CreatedToUtc = CreatedToUtc?.ToString("o") });
    }

    // Safely remove a category label by moving all articles in that category to Uncategorized (null)
    // This avoids destructive deletion of rows.
    public async Task<IActionResult> OnPostDeleteCategoryAsync(string category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            TempData["StatusMessage"] = "Category required.";
            return RedirectToPage("./Index");
        }

        var target = category.Trim();

        // Use  for case-insensitive comparison (translates to PostgreSQL ILIKE)
        var toUpdate = await _db.KnowledgeArticles
            .Where(a => a.Category != null && a.Category.ToLower() == target.ToLower())
            .ToListAsync();

        if (toUpdate.Count == 0)
        {
            TempData["StatusMessage"] = $"No articles found in category '{target}'.";
            return RedirectToPage("./Index");
        }

        foreach (var a in toUpdate)
        {
            a.Category = null; // move to Uncategorized
        }

        await _db.SaveChangesAsync();

        TempData["StatusMessage"] = $"Moved {toUpdate.Count} article(s) from category '{target}' to Uncategorized.";
        return RedirectToPage("./Index");
    }
}
