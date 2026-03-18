using Microsoft.AspNetCore.Mvc.RazorPages;
using PublicTicketSystem.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using Microsoft.AspNetCore.Authorization;
using PublicTicketSystem.Services;
using System.Security.Claims;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Pages.Knowledge;

[Authorize(Roles = "Admin")]
public class CleanupModel(ApplicationDbContext db, IAuditService audit) : PageModel
{
    public Dictionary<string,int> Counts { get; set; } = new();
    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        var all = await db.KnowledgeArticles.AsNoTracking().ToListAsync();
        Counts = all.GroupBy(a => a.Category ?? "Uncategorized").ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<IActionResult> OnPostDeleteAsync(string category)
    {
        if (string.IsNullOrEmpty(category)) category = "Uncategorized";
        var toDelete = await db.KnowledgeArticles.Where(a => (a.Category ?? "Uncategorized") == category).ToListAsync();
        if (toDelete.Count == 0) { StatusMessage = "No articles found."; return new JsonResult(new { success = true }); }
        var before = await db.KnowledgeArticles.CountAsync();

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            db.KnowledgeArticles.RemoveRange(toDelete);
            var affected = await db.SaveChangesAsync();

            // Expect affected to equal number of entities removed
            if (affected != toDelete.Count)
            {
                await tx.RollbackAsync();
                StatusMessage = "Delete aborted: unexpected number of rows affected. No changes were applied.";
                return new JsonResult(new { success = true });
            }

            await tx.CommitAsync();

            // Audit log
            try
            {
                var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
                await audit.LogAsync("KnowledgeArticle", 0, "BulkDelete", userId, $"Deleted {toDelete.Count} articles in '{category}'");
            }
            catch { }

            StatusMessage = $"Deleted {toDelete.Count} article(s) in '{category}'.";
            return new JsonResult(new { success = true });
        }
        catch (System.Exception ex)
        {
            try { await tx.RollbackAsync(); } catch { }
            StatusMessage = $"Delete failed: {ex.Message}";
            return new JsonResult(new { success = true });
        }
    }

    public async Task<IActionResult> OnPostRemoveDuplicatesAsync(string category)
    {
        if (string.IsNullOrEmpty(category)) category = "Uncategorized";
        // Keep the newest article per title (by CreatedAt), remove other duplicates
        var articles = await db.KnowledgeArticles.Where(a => (a.Category ?? "Uncategorized") == category).OrderByDescending(a => a.CreatedAt).ToListAsync();
        var seen = new HashSet<string>();
        var toRemove = new List<KnowledgeArticle>();
        foreach (var a in articles)
        {
            var titleKey = (a.Title ?? string.Empty).Trim();
            if (!seen.Add(titleKey))
            {
                toRemove.Add(a);
            }
        }

        if (toRemove.Count == 0) { StatusMessage = "No duplicates found."; return new JsonResult(new { success = true }); }

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            db.KnowledgeArticles.RemoveRange(toRemove);
            var affected = await db.SaveChangesAsync();

            if (affected != toRemove.Count)
            {
                await tx.RollbackAsync();
                StatusMessage = "Remove duplicates aborted: unexpected number of rows affected. No changes were applied.";
                return new JsonResult(new { success = true });
            }

            await tx.CommitAsync();

            // Audit log
            try
            {
                var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
                await audit.LogAsync("KnowledgeArticle", 0, "RemoveDuplicates", userId, $"Removed {toRemove.Count} duplicate articles in '{category}'");
            }
            catch { }

            StatusMessage = $"Removed {toRemove.Count} duplicate article(s) in '{category}'.";
            return new JsonResult(new { success = true });
        }
        catch (System.Exception ex)
        {
            try { await tx.RollbackAsync(); } catch { }
            StatusMessage = $"Remove duplicates failed: {ex.Message}";
            return new JsonResult(new { success = true });
        }
    }
}
