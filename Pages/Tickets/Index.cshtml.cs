using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Pages.Tickets;

[Authorize]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _db;
    public IndexModel(ApplicationDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public string? Filter { get; set; } = "all"; // all | mine | incidents

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; } // null/"" = ongoing, "resolved" = resolved

    [BindProperty(SupportsGet = true)]
    public string? View { get; set; } // null | team

    [BindProperty(SupportsGet = true)]
    public bool ShowInactive { get; set; } = false;

    [BindProperty(SupportsGet = true)]
    public bool ShowActivities { get; set; } = true;

    [BindProperty(SupportsGet = true)]
    public bool Home { get; set; } = false;
public string PageTitle { get; private set; } = "Ongoing Tickets";

    public bool IsResolvedView => string.Equals(Status, "resolved", StringComparison.OrdinalIgnoreCase);

    public List<Ticket> Tickets { get; private set; } = new();
    public Dictionary<int, int> DisplayTicketIds { get; private set; } = new();

    public async Task OnGetAsync()
    {
        // Force Home mode from query string as well, so /Tickets?view=team&home=1 always hides the title.
        if (!Home && Request.Query.TryGetValue("home", out var homeValue))
        {
            var hv = homeValue.ToString();
            Home = string.Equals(hv, "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(hv, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(hv, "yes", StringComparison.OrdinalIgnoreCase);
        }

        var q = _db.Tickets
            .AsNoTracking()
            .Include(t => t.Project)
            .Include(t => t.AssignedToUser)
            .AsQueryable();

        var isTeamView = string.Equals(View, "team", StringComparison.OrdinalIgnoreCase);

        if (isTeamView)
        {
            PageTitle = Home ? string.Empty : "Team Work";

            // Team Work view ignores "Filter" and "Status" tabs and uses checkboxes instead.
            Filter = "all";
            Status = null;

            // ShowActivities => non-resolved items, ShowInactive => resolved items
            if (ShowActivities && ShowInactive)
            {
                // include everything
            }
            else if (ShowActivities)
            {
                q = q.Where(t => t.Status != TicketStatus.Resolved);
            }
            else if (ShowInactive)
            {
                q = q.Where(t => t.Status == TicketStatus.Resolved);
            }
            else
            {
                q = q.Where(t => false);
            }
        }
        else
        {
            // Force My Work / My Requests / All Tickets to use the SAME layout + filtering behavior
            // as Team Work (checkbox-driven instead of tab-driven).
            PageTitle = string.Equals(Filter, "mine", StringComparison.OrdinalIgnoreCase)
                ? "My Work"
                : (string.Equals(Filter, "incidents", StringComparison.OrdinalIgnoreCase)
                    ? "My Requests"
                    : "All Tickets");

            // Backward-compatible: if older links pass ?status=resolved, map it to the new checkbox model.
            if (string.Equals(Status, "resolved", StringComparison.OrdinalIgnoreCase))
            {
                ShowActivities = false;
                ShowInactive = true;
            }

            // ShowActivities => non-resolved items, ShowInactive => resolved items
            if (ShowActivities && ShowInactive)
            {
                // include everything
            }
            else if (ShowActivities)
            {
                q = q.Where(t => t.Status != TicketStatus.Resolved);
            }
            else if (ShowInactive)
            {
                q = q.Where(t => t.Status == TicketStatus.Resolved);
            }
            else
            {
                q = q.Where(t => false);
            }
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

if (!isTeamView)
{
if (string.Equals(Filter, "mine", StringComparison.OrdinalIgnoreCase))
{
    if (!string.IsNullOrEmpty(userId))
        q = q.Where(t => t.AssignedToUserId == userId);
    else
        q = q.Where(t => false);
}
else if (string.Equals(Filter, "incidents", StringComparison.OrdinalIgnoreCase))
{
    if (!string.IsNullOrEmpty(userId))
        q = q.Where(t => t.CreatedByUserId == userId);
    else
        q = q.Where(t => false);
}
else
{
    Filter = "all";
}
}

Tickets = (await q.ToListAsync())
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .ToList();

        var orderedTicketIds = await _db.Tickets
            .AsNoTracking()
            .OrderBy(t => t.Id)
            .Select(t => t.Id)
            .ToListAsync();

        DisplayTicketIds = orderedTicketIds
            .Select((id, index) => new { id, display = index + 1 })
            .ToDictionary(x => x.id, x => x.display);
    }
}
