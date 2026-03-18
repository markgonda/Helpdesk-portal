using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using System.Security.Claims;
using System.Linq;
using PublicTicketSystem.Services;
using System.Threading.Tasks;
using Microsoft.Extensions.Primitives;

namespace PublicTicketSystem.Pages.Knowledge;

public class CreateModel(ApplicationDbContext db, IAuditService audit) : PageModel
{
    private readonly ApplicationDbContext _db = db;
    private readonly IAuditService _audit = audit;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPost()
    {
        var isAjax = !StringValues.IsNullOrEmpty(Request.Headers.XRequestedWith) &&
                     string.Equals(Request.Headers.XRequestedWith.ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        // If client JS failed to sync the editor into the hidden input, try to read form collection directly
        if (string.IsNullOrWhiteSpace(Input.Description) && Request.HasFormContentType)
        {
            var fallback = Request.Form["Input.Description"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(fallback)) Input.Description = fallback;
        }

        if (!ModelState.IsValid)
        {
            if (isAjax)
            {
                var errors = ModelState
                    .Where(kv => kv.Value != null && kv.Value.Errors != null && kv.Value.Errors.Count > 0)
                    .ToDictionary(kv => kv.Key, kv => kv.Value!.Errors
                        .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? (e.Exception?.Message ?? string.Empty) : e.ErrorMessage)
                        .Where(s => !string.IsNullOrEmpty(s)).ToArray());

                return BadRequest(new { errors });
            }

            return new JsonResult(new { success = false, message = "Delete failed." });
        }

        // persist knowledge article to database
        var article = new KnowledgeArticle
        {
            Title = (Input.Title ?? string.Empty).Trim(),
            Description = Input.Description ?? string.Empty,
            Category = string.IsNullOrWhiteSpace(Input.Category) ? null : Input.Category.Trim(),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = User?.FindFirstValue(ClaimTypes.NameIdentifier)
        };

        _db.KnowledgeArticles.Add(article);
        await _db.SaveChangesAsync();

        // Audit log creation
        try
        {
            var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
            await _audit.LogAsync("KnowledgeArticle", article.Id, "Created", userId, $"Title='{article.Title}', Category='{article.Category ?? "Uncategorized"}'");
        }
        catch { }

        TempData["StatusMessage"] = $"Knowledge article created (id={article.Id}, category='{article.Category ?? "Uncategorized"}').";

        // If this was an AJAX request (from the layout quick-create), return JSON so the layout JS can stay on the page.
        if (isAjax)
        {
            return new JsonResult(new { success = true, message = "Knowledge article created.", category = article.Category ?? "Uncategorized", id = article.Id });
        }

        // For normal POSTs, redirect to the KB index for the article's category and include createdId
        // so the index page can render the created article title and description inline.
        return RedirectToPage("/Knowledge/KbIndex", new { createdId = article.Id, kbCategory = article.Category ?? "Uncategorized" });
    }

    public class InputModel
    {
        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        // HTML produced by the editor
        [Required]
        public string Description { get; set; } = string.Empty;

        // Optional category to navigate to after create
        public string? Category { get; set; }
    }
}
