using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using System.Threading.Tasks;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using PublicTicketSystem.Services;
using System;
using Microsoft.EntityFrameworkCore;

namespace PublicTicketSystem.Pages.Knowledge;

[Authorize]
public class EditModel(ApplicationDbContext db, ISafeDeleteService safeDelete, IAuditService audit) : PageModel
{
    private readonly ApplicationDbContext _db = db;
    private readonly ISafeDeleteService _safeDelete = safeDelete;
    private readonly IAuditService _audit = audit;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public KnowledgeArticle? Article { get; set; }
    // Debug info for troubleshooting edit/authorization issues
    public string? DebugUserId { get; set; }
    public bool DebugCanEdit { get; set; }

    bool CanEditArticle(KnowledgeArticle article)
    {
        if (User?.Identity?.IsAuthenticated != true) return false;
        if (User.IsInRole("Admin") || User.IsInRole("Developer")) return true;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return !string.IsNullOrEmpty(userId) && article.CreatedByUserId == userId;
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Article = await _db.KnowledgeArticles.FindAsync(id);
        if (Article == null) return NotFound();
        // populate debug info before enforcing authorization so the page can show context when allowed
        DebugUserId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
        DebugCanEdit = CanEditArticle(Article);
        if (!DebugCanEdit) return Forbid();

        Input.Id = Article.Id;
        Input.Title = Article.Title;
        Input.Description = Article.Description;
        Input.Category = Article.Category;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        // Ensure we have the latest entity from the database
        var entity = await _db.KnowledgeArticles.FindAsync(Input.Id);
        if (entity == null) return NotFound();

        // populate debug info for post as well
        DebugUserId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
        DebugCanEdit = CanEditArticle(entity);
        if (!DebugCanEdit) return Forbid();

        // If client JS failed to sync the Quill editor into the hidden input, try to read form collection directly
        if (string.IsNullOrWhiteSpace(Input.Description) && Request.HasFormContentType)
        {
            var fallback = Request.Form["Input.Description"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(fallback)) Input.Description = fallback;
        }

        // Update only the fields the user edited. Do NOT touch Category unless it was posted.
        entity.Title = Input.Title?.Trim() ?? string.Empty;
        entity.Description = Input.Description ?? string.Empty;

        var categoryPosted = Request.HasFormContentType && (Request.Form.ContainsKey("Input.Category") || Request.Form.ContainsKey("Category"));
        if (categoryPosted)
        {
            entity.Category = string.IsNullOrWhiteSpace(Input.Category) ? null : Input.Category.Trim();
        }

        // EF Core tracks the entity; just save changes
        await _db.SaveChangesAsync();

        await _audit.LogAsync("KnowledgeArticle", entity.Id, "Updated", DebugUserId, $"Title='{entity.Title}', Category='{entity.Category ?? "Uncategorized"}'");

        TempData["StatusMessage"] = "Knowledge article updated.";
        // After editing an article, return to its Details page so the user sees the updated article.
        return RedirectToPage("/Knowledge/Details", new { id = entity.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        var article = await _db.KnowledgeArticles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == Input.Id);
        if (article == null) return NotFound();
        if (!CanEditArticle(article)) return Forbid();

        var cat = string.IsNullOrWhiteSpace(article.Category) ? "Uncategorized" : article.Category;
        var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var ctx = new { User = User?.Identity?.Name, UserId = userId, RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(), Path = HttpContext?.Request?.Path.Value, TimeUtc = DateTime.UtcNow };

        var result = await _safeDelete.SafeDeleteArticleAsync(Input.Id, userId, ctx);
        TempData["StatusMessage"] = result.Message;
        return RedirectToPage("/Knowledge/KbIndex", new { kbCategory = cat });
    }

    public class InputModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Category { get; set; }
    }
}
