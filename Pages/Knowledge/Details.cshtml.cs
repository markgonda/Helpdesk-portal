using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Security.Claims;
using System.Linq;
using PublicTicketSystem.Data;
using PublicTicketSystem.Services;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Models;
using PublicTicketSystem.Utilities;

namespace PublicTicketSystem.Pages.Knowledge;

public class DetailsModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly ISafeDeleteService _safeDelete;
    private readonly IAuditService _audit;
    public DetailsModel(ApplicationDbContext db, ISafeDeleteService safeDelete, IAuditService audit) { _db = db; _safeDelete = safeDelete; _audit = audit; }

    public KnowledgeArticle? Article { get; set; }
    // Inline edit support
    [BindProperty]
    public int EditId { get; set; }

    [BindProperty]
    public string? EditTitle { get; set; }

    [BindProperty]
    public string? EditDescription { get; set; }

    public bool IsEditing { get; set; }

    bool CanEditArticle(KnowledgeArticle article)
    {
        if (User?.Identity?.IsAuthenticated != true) return false;
        if (User.IsInRole("Admin") || User.IsInRole("Developer")) return true;
        var userId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        return !string.IsNullOrEmpty(userId) && article.CreatedByUserId == userId;
    }

    public async Task<IActionResult> OnGetAsync(int id, bool edit = false)
    {
        Article = await _db.KnowledgeArticles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (Article == null) return NotFound();

        IsEditing = edit && CanEditArticle(Article);

        if (IsEditing)
        {
            EditId = Article.Id;
            EditTitle = Article.Title;
            EditDescription = Article.Description;
        }

        // Track views for the "Viewed" tab (AuditLogs Action="Viewed"). De-dupe within 5 minutes.
        var viewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(viewerId))
        {
            var cutoff = DateTimeOffset.UtcNow.AddMinutes(-5);
            var recentlyViewed = await _db.AuditLogs.AsNoTracking().AnyAsync(a =>
                a.UserId == viewerId &&
                a.EntityName == "KnowledgeArticle" &&
                a.EntityId == id &&
                a.Action == "Viewed" &&
                a.Timestamp >= cutoff);

            if (!recentlyViewed)
            {
                await _audit.LogAsync("KnowledgeArticle", id, "Viewed", viewerId, changes: null);
            }
        }

        // Render the page (this previously returned JSON by mistake, which broke article viewing)
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var article = await _db.KnowledgeArticles.FindAsync(EditId);
        if (article == null) return NotFound();
        if (!CanEditArticle(article)) return Forbid();

        // Use separate edit fields so Cancel can simply discard EditTitle/EditDescription
        article.Title = (EditTitle ?? string.Empty).Trim();
        article.Description = EditDescription ?? string.Empty;

        _db.KnowledgeArticles.Update(article);
        await _db.SaveChangesAsync();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await _audit.LogAsync("KnowledgeArticle", article.Id, "Updated", userId, $"Title='{article.Title}', Category='{article.Category ?? "Uncategorized"}'");

        TempData["StatusMessage"] = "Knowledge article updated.";
        return RedirectToPage("./Details", new { id = article.Id });
    }

    public async Task<IActionResult> OnPostEditAsync(int id)
    {
        // Enter edit mode server-side so the page shows the populated inline editor
        Article = await _db.KnowledgeArticles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (Article == null) return NotFound();
        IsEditing = true;
        EditId = Article.Id;
        EditTitle = Article.Title;
        EditDescription = Article.Description;
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (User?.Identity?.IsAuthenticated != true) return Forbid();

        var article = await _db.KnowledgeArticles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (article == null) return NotFound();

        var kbCategory = string.IsNullOrWhiteSpace(article.Category) ? "Uncategorized" : article.Category;
        var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var ctx = new { User = User?.Identity?.Name, UserId = userId, RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(), Path = HttpContext?.Request?.Path.Value, TimeUtc = DateTime.UtcNow };

        var result = await _safeDelete.SafeDeleteArticleAsync(id, userId, ctx);
        TempData["StatusMessage"] = result.Message;
        return RedirectToPage("/Knowledge/KbIndex", new { kbCategory });
    }

    public class EditInput
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Category { get; set; }
    }
}