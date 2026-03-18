using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authorization;
using PublicTicketSystem.Data;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace PublicTicketSystem.Pages.Admin.Tickets;

[Authorize(Roles = "Admin")]
public class CleanupDescriptionsModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public CleanupDescriptionsModel(ApplicationDbContext db) => _db = db;

    public int MatchingCount { get; set; }
    public int RowsUpdated { get; set; }

    public async Task OnGetAsync()
    {
        try
        {
            MatchingCount = await _db.Tickets.AsNoTracking()
                .Where(t => t.Description != null && EF.Functions.Like(t.Description, "<p>%</p>"))
                .CountAsync();
        }
        catch
        {
            MatchingCount = 0;
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // Perform in-DB replacement: remove a single outer <p>...</p> wrapper
        // Use PostgreSQL regexp_replace with singleline ('s') flag
        var sql = "UPDATE ticket_system.\"Tickets\" SET \"Description\" = regexp_replace(\"Description\", '^\\s*<p>(.*?)</p>\\s*$', '\\1', 's') WHERE \"Description\" ~ '^\\s*<p>.*</p>\\s*$';";
        try
        {
            RowsUpdated = await _db.Database.ExecuteSqlRawAsync(sql);
            TempData["StatusMessage"] = $"Cleaned {RowsUpdated} ticket descriptions.";
        }
        catch (System.Exception ex)
        {
            TempData["StatusMessage"] = $"Cleanup failed: {ex.Message}";
        }

        return new JsonResult(new { success = true });
    }
}
