using Microsoft.AspNetCore.Mvc.RazorPages;
using PublicTicketSystem.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Models;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using PublicTicketSystem.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System;
using PublicTicketSystem.Utilities;

namespace PublicTicketSystem.Pages.Knowledge
{
    public class KbIndexModel : PageModel
    {
        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditService _audit;
        private readonly ISafeDeleteService _safeDelete;

        public KbIndexModel(ApplicationDbContext db, IWebHostEnvironment env, IAuditService audit, ISafeDeleteService safeDelete)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _env = env ?? throw new ArgumentNullException(nameof(env));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _safeDelete = safeDelete ?? throw new ArgumentNullException(nameof(safeDelete));
        }

        public Dictionary<string, List<KnowledgeArticle>> ArticlesByCategory { get; set; } = new();
        public Dictionary<string, int> CategoryCounts { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> CategoryDescriptions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Categories { get; private set; } = new();
        public string SelectedCategory { get; private set; } = "";
        public int? CreatedId { get; set; }
        public bool CanBulkDelete { get; set; }
        public Dictionary<int, int> DisplayArticleIds { get; private set; } = new();

        public async Task OnGetAsync(string? kbCategory = null, int? createdId = null)
        {
            // prevent caching so that after deletes the browser won't show stale content
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";

            CreatedId = createdId;
            CanBulkDelete = (_env?.EnvironmentName == "Development") || (User?.IsInRole("Admin") == true);

            var all = await _db.KnowledgeArticles.AsNoTracking().ToListAsync();

            DisplayArticleIds = all
                .OrderBy(a => a.Id)
                .Select((a, index) => new { a.Id, DisplayId = index + 1 })
                .ToDictionary(x => x.Id, x => x.DisplayId);

            ArticlesByCategory = all
                .GroupBy(a => (a.Category ?? "Uncategorized").Trim())
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            CategoryCounts = ArticlesByCategory
                .ToDictionary(kv => kv.Key, kv => kv.Value?.Count ?? 0, StringComparer.OrdinalIgnoreCase);

            Categories = CategoryCounts.Keys.OrderBy(k => k).ToList();
            SelectedCategory = Categories.FirstOrDefault() ?? "Uncategorized";
string? targetCategory = null;
            if (!string.IsNullOrEmpty(kbCategory))
            {
                try { targetCategory = Uri.UnescapeDataString(kbCategory).Trim(); } catch { targetCategory = kbCategory?.Trim(); }
            }

            CategoryDescriptions = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Document Control"] = "Articles related to Document Control.",
                ["Accounts and Access"] = "Articles related to account setup, password policies, account access and security, including Microsoft Authenticator.",
                ["Computer, Device, and Printer Support"] = "Articles related to Computer, Device, and Printer Support.",
                ["Software and Applications"] = "Articles related to specific software, Microsoft applications such as Teams and OneDrive, and more.",
                ["Uncategorized"] = "General knowledge base articles"
            };

            if (createdId.HasValue)
            {
                var createdArticle = all.FirstOrDefault(a => a.Id == createdId.Value);
                if (createdArticle != null)
                {
                    targetCategory = (createdArticle.Category ?? "Uncategorized").Trim();
                }
            }

            if (!string.IsNullOrEmpty(targetCategory))
            {
                SelectedCategory = targetCategory;
            }

            if (!string.IsNullOrEmpty(targetCategory))
            {
                var match = ArticlesByCategory.Keys.FirstOrDefault(k => string.Equals(k, targetCategory, StringComparison.OrdinalIgnoreCase));
                if (match != null && ArticlesByCategory.TryGetValue(match, out var list))
                {
                    ArticlesByCategory = new() { [match] = list };
                }
                else
                {
                    ArticlesByCategory = new() { [targetCategory] = new() };
                }
            }

            try
            {
                var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
                var totals = string.Join(",", ArticlesByCategory.Select(kv => kv.Key + ":" + kv.Value.Count));
                await _audit.LogAsync("KbIndex", 0, "Viewed", userId, $"requested={kbCategory ?? "(none)"}, createdId={createdId?.ToString() ?? "(none)"}, shown={totals}");
            }
            catch { }
        }

        // Inline delete handler that preserves referer / filter state
        public async Task<IActionResult> OnPostDeleteAsync(int id, string? returnCategory)
        {
            if (id <= 0) return BadRequest();

            var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
            var ctx = new
            {
                User = User?.Identity?.Name,
                UserId = userId,
                RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(),
                Path = HttpContext?.Request?.Path.Value,
                TimeUtc = DateTime.UtcNow
            };

            var result = await _safeDelete.SafeDeleteArticleAsync(id, userId, ctx);
            TempData["StatusMessage"] = result.Message;

            var refererAfter = Request.Headers.Referer.ToString();
            if (!string.IsNullOrEmpty(refererAfter))
            {
                var sep = refererAfter.Contains('?') ? '&' : '?';
                return Redirect(refererAfter + sep + "t=" + DateTime.UtcNow.Ticks);
            }

            return this.RedirectToPageWithQuery("/Knowledge/KbIndex");
        }

        // AJAX delete (used by KB index to remove the card without a full refresh)
        public async Task<IActionResult> OnPostDeleteAjaxAsync(int id)
        {
            if (id <= 0) return new JsonResult(new { success = false, message = "Invalid id." });

            var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
            var ctx = new
            {
                User = User?.Identity?.Name,
                UserId = userId,
                RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(),
                Path = HttpContext?.Request?.Path.Value,
                TimeUtc = DateTime.UtcNow,
                Mode = "Ajax"
            };

            var result = await _safeDelete.SafeDeleteArticleAsync(id, userId, ctx);
            return new JsonResult(new { success = result.Success, aborted = result.Aborted, notFound = result.NotFound, message = result.Message, id });
        }

        public async Task<IActionResult> OnPostBulkDeleteAsync(string? category)
        {
            var allowed = string.Equals(_env.EnvironmentName, "Development", StringComparison.OrdinalIgnoreCase) || (User?.IsInRole("Admin") == true);
            if (!allowed) return Forbid();
            var target = string.IsNullOrEmpty(category) ? "Uncategorized" : category!;
            var toDelete = await _db.KnowledgeArticles.Where(a => (a.Category ?? "Uncategorized") == target).ToListAsync();
            if (toDelete == null || toDelete.Count == 0)
            {
                TempData["StatusMessage"] = "No articles found to delete.";
                    return this.RedirectToPageWithQuery("/Knowledge/KbIndex");
            }

            var count = toDelete.Count;
            _db.KnowledgeArticles.RemoveRange(toDelete);
            await _db.SaveChangesAsync();

            try
            {
                var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
                await _audit.LogAsync("KnowledgeArticle", 0, "BulkDelete", userId, $"Deleted {count} articles in category '{target}'");
            }
            catch { }

            TempData["StatusMessage"] = $"Deleted {count} knowledge article(s) in category '{target}'.";
                return this.RedirectToPageWithQuery("/Knowledge/KbIndex");
        }
    }
}
