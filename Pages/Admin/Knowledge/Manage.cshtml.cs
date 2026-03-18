using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace PublicTicketSystem.Pages.Admin.Knowledge;

[Authorize(Roles = "Admin")]
public class ManageModel : PageModel
{
    private readonly ApplicationDbContext _db;
    public ManageModel(ApplicationDbContext db) => _db = db;

    public List<KnowledgeArticle> Articles { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        Articles = await _db.KnowledgeArticles.OrderBy(a => a.Id).ToListAsync();
    }

    public async Task<IActionResult> OnPostUpdateCategoryAsync(int id, string? category)
    {
        var entity = await _db.KnowledgeArticles.AsTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (entity == null) return NotFound();
        entity.Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            StatusMessage = "Category updated.";
            return new JsonResult(new { success = true });
        }
        catch
        {
            try { await tx.RollbackAsync(); } catch { }
            throw;
        }
    }
}
