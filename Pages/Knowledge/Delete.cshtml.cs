using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using PublicTicketSystem.Utilities;

namespace PublicTicketSystem.Pages.Knowledge;

[Authorize]
[ValidateAntiForgeryToken]
public class DeleteModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly PublicTicketSystem.Utilities.SqlDebugCollector? _collector;

    public DeleteModel(ApplicationDbContext db, PublicTicketSystem.Utilities.SqlDebugCollector? collector)
    {
        _db = db;
        _collector = collector;
    }

    public KnowledgeArticle? Article { get; set; }

    // Allow any authenticated user to perform deletes (matches Tickets controller behavior)
    bool CanEditArticle()
    {
        return User?.Identity?.IsAuthenticated == true;
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Article = await _db.KnowledgeArticles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (Article == null) return NotFound();
        if (!CanEditArticle()) return Forbid();
        return new JsonResult(new { success = false, message = "Delete failed." });
    }

    public async Task<IActionResult> OnPostAsync(int id, string? returnCategory)
    {
        // ensure AsyncLocal accessor references the per-request collector so the global logger forwards messages
        if (_collector != null)
        {
            PublicTicketSystem.Utilities.SqlDebugCollectorAccessor.Current = _collector;
        }

        var article = await _db.KnowledgeArticles.AsTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (article == null) return NotFound();
        if (!CanEditArticle()) return Forbid();

        var articlesBefore = await _db.KnowledgeArticles.CountAsync();
        var ticketsBefore = await _db.Tickets.CountAsync();

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.KnowledgeArticles.Remove(article);
            await _db.SaveChangesAsync();

            // dump any captured SQL from the per-request collector to TempData for debugging (short list)
            try
            {
                var msgs = _collector?.ToString() ?? PublicTicketSystem.Utilities.SqlDebugCollectorAccessor.Current?.ToString();
                if (!string.IsNullOrEmpty(msgs)) TempData["SqlDebug"] = msgs.Length > 2000 ? msgs.AsSpan(0, 2000).ToString() + "..." : msgs;
            }
            catch { }

            var articlesAfter = await _db.KnowledgeArticles.CountAsync();
            var ticketsAfter = await _db.Tickets.CountAsync();

            // Surface helpful debug info to the KB index page so callers can see what was requested
            try
            {
                var dbg = $"returnCategory={(returnCategory ?? "(null)")}; articlesBefore={articlesBefore}; articlesAfter={articlesAfter}; ticketsBefore={ticketsBefore}; ticketsAfter={ticketsAfter}";
                // prefer appending to any existing SqlDebug captured above
                var existing = TempData["SqlDebug"] as string;
                TempData["SqlDebug"] = string.IsNullOrEmpty(existing) ? dbg : existing + "\n" + dbg;
            }
            catch { }

            if (articlesBefore - articlesAfter != 1 || ticketsBefore != ticketsAfter)
            {
                await tx.RollbackAsync();
                TempData["StatusMessage"] = "Delete aborted: unexpected number of rows affected. No changes were applied.";
                // Prefer to return to the referring page (preserves any querystring/filter state)
                var referer = Request.Headers.Referer.ToString();
                if (!string.IsNullOrEmpty(referer))
                {
                    var sep = referer.Contains('?') ? '&' : '?';
                    return Redirect(referer + sep + "t=" + System.DateTime.UtcNow.Ticks);
                }
                return this.RedirectToPageWithQuery("/Knowledge/KbIndex");
            }

            await tx.CommitAsync();
            TempData["StatusMessage"] = "Knowledge article deleted.";
            var refererAfter = Request.Headers.Referer.ToString();
            if (!string.IsNullOrEmpty(refererAfter))
            {
                var sep = refererAfter.Contains('?') ? '&' : '?';
                return Redirect(refererAfter + sep + "t=" + System.DateTime.UtcNow.Ticks);
            }
            return this.RedirectToPageWithQuery("/Knowledge/KbIndex");
        }
        catch (Exception ex)
        {
            try { await tx.RollbackAsync(); } catch { }
            TempData["StatusMessage"] = $"Delete failed: {ex.Message}";
            var refererEx = Request.Headers.Referer.ToString();
            if (!string.IsNullOrEmpty(refererEx))
            {
                var sep = refererEx.Contains('?') ? '&' : '?';
                return Redirect(refererEx + sep + "t=" + System.DateTime.UtcNow.Ticks);
            }
            return this.RedirectToPageWithQuery("/Knowledge/KbIndex");
        }
    }
}
