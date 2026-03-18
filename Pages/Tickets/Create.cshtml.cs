using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using PublicTicketSystem.Utilities;

namespace PublicTicketSystem.Pages.Tickets;

[Authorize]
public class CreateModel : PageModel
{
    private readonly ApplicationDbContext _db;
    public CreateModel(ApplicationDbContext db) => _db = db;

    [BindProperty]
    public Ticket Ticket { get; set; } = new();

    public bool HasProjects { get; private set; }
    public List<SelectListItem> ProjectOptions { get; private set; } = new();
    public List<SelectListItem> AssignedUserOptions { get; private set; } = new();
    public List<SelectListItem> ClassificationOptions { get; } =
        Enum.GetValues<TicketClassification>().Select(v => new SelectListItem(v.ToString(), v.ToString())).ToList();
    public List<SelectListItem> PriorityOptions { get; } =
        Enum.GetValues<TicketPriority>().Select(v => new SelectListItem(v.ToString(), v.ToString())).ToList();

    public List<SelectListItem> StatusOptions { get; } = new()
    {
        new SelectListItem("Active", TicketStatus.Active.ToString()),
        new SelectListItem("In Progress", TicketStatus.InProgress.ToString()),
        new SelectListItem("Resolved", TicketStatus.Resolved.ToString())
    };

    public async Task OnGetAsync()
    {
        await LoadProjectsAsync();
        await LoadUsersAsync();
        Ticket.Status = TicketStatus.Active;
        Ticket.Priority = TicketPriority.Medium;
        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadProjectsAsync();
        await LoadUsersAsync();
        if (!HasProjects) return new JsonResult(new { success = false, message = "Delete failed." });

        if (string.IsNullOrWhiteSpace(Ticket.Title))
            ModelState.AddModelError("Ticket.Title", "Title is required.");

        if (!ModelState.IsValid) return new JsonResult(new { success = false, message = "Delete failed." });

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        Ticket.CreatedByUserId = userId;
        Ticket.CreatedAt = DateTimeOffset.UtcNow;
        Ticket.Description = NormalizeDescription(Ticket.Description);
        Ticket.Status = AutoUpdateStatusForWork(Ticket.Status, Ticket.AssignedToUserId, userId);
        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;

        _db.Tickets.Add(Ticket);
        await _db.SaveChangesAsync();

        return RedirectToPage("/Tickets/Index");
    }

    public async Task<IActionResult> OnGetEmployeeSearchAsync(string term)
    {
        term = (term ?? string.Empty).Trim();
        if (term.Length < 2)
            return new JsonResult(Array.Empty<object>());

        var q = _db.Users.AsNoTracking();

        var users = await q
            .Where(u =>
                (u.UserName != null && EF.Functions.Like(u.UserName, $"%{term}%")) ||
                (u.Email != null && EF.Functions.Like(u.Email, $"%{term}%")) ||
                (u.FullName != null && EF.Functions.Like(u.FullName, $"%{term}%")) ||
                (u.FirstName != null && EF.Functions.Like(u.FirstName, $"%{term}%")) ||
                (u.LastName != null && EF.Functions.Like(u.LastName, $"%{term}%")))
            .OrderBy(u => u.UserName)
            .Select(u => new
            {
                userName = u.UserName,
                email = u.Email,
                fullName = u.FullName,
                firstName = u.FirstName,
                lastName = u.LastName
            })
            .Take(10)
            .ToListAsync();

        return new JsonResult(users);
    }

    private async Task LoadUsersAsync()
    {
        var users = await _db.Users.AsNoTracking()
            .OrderBy(u => u.UserName)
            .Select(u => new
            {
                u.Id,
                u.UserName,
                u.Email,
                u.FullName,
                u.FirstName,
                u.LastName
            })
            .ToListAsync();

        AssignedUserOptions = users
            .Select(u =>
            {
                var name = u.FullName;
                if (string.IsNullOrWhiteSpace(name))
                {
                    var firstLast = $"{u.FirstName} {u.LastName}".Trim();
                    name = string.IsNullOrWhiteSpace(firstLast) ? u.UserName : firstLast;
                }

                return new SelectListItem(name ?? u.UserName ?? "(unknown)", u.Id);
            })
            .ToList();

        AssignedUserOptions.Insert(0, new SelectListItem("-- Unassigned --", ""));
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return description;

        var trimmed = description.Trim();
        var match = RegexHelpers.OuterParagraphRegex().Match(trimmed);
        return match.Success ? match.Groups[1].Value.Trim() : trimmed;
    }

    private static TicketStatus AutoUpdateStatusForWork(TicketStatus requestedStatus, string? assignedToUserId, string? actingUserId)
    {
        if (requestedStatus == TicketStatus.Resolved)
            return TicketStatus.Resolved;

        if (!string.IsNullOrWhiteSpace(assignedToUserId) || !string.IsNullOrWhiteSpace(actingUserId))
            return TicketStatus.InProgress;

        return TicketStatus.Active;
    }

    private async Task LoadProjectsAsync()
    {
        var projects = await _db.Projects.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        HasProjects = projects.Count > 0;

        ProjectOptions = projects
            .Select(p => new SelectListItem(p.Name, p.Id.ToString()))
            .ToList();

        if (HasProjects)
            ProjectOptions.Insert(0, new SelectListItem("-- Select --", "", true, false));
    }
}
