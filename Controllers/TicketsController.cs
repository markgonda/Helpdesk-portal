using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using PublicTicketSystem.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc.Rendering;
using PublicTicketSystem.Hubs;
using Microsoft.Extensions.Primitives;
using Microsoft.AspNetCore.Http;

namespace PublicTicketSystem.Controllers
{
    [Authorize]
    public class TicketsController(ApplicationDbContext context, IAuditService audit, TicketNotificationService notify, IHubContext<TicketHub> hub, ISafeDeleteService safeDelete) : Controller
    {
        // static readonly to avoid allocating the same array repeatedly
        private static readonly string[] s_invalidTicketData = ["Invalid ticket data."];

        private readonly ApplicationDbContext _context = context;
        private readonly IAuditService _audit = audit;
        private readonly TicketNotificationService _notify = notify;
        private readonly IHubContext<TicketHub> _hub = hub;
        private readonly ISafeDeleteService _safeDelete = safeDelete;

        // helper to determine AJAX/XHR requests safely
        private static bool IsAjaxRequest(HttpRequest request)
        {
            var header = request.Headers.XRequestedWith;
            return !StringValues.IsNullOrEmpty(header) && string.Equals(header.ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        }

        

// GET: Tickets/EmployeeSearch?term=...
[HttpGet]
public async Task<IActionResult> EmployeeSearch(string term)
{
    term = term?.Trim() ?? string.Empty;
    if (term.Length == 0) return Json(Array.Empty<string>());

    var results = await _context.Users.AsNoTracking()
        .Select(u => new
        {
            FullName = (u as ApplicationUser)!.FullName,
            Email = u.Email,
            UserName = u.UserName
        })
        .Where(x =>
            (!string.IsNullOrEmpty(x.FullName) && x.FullName != null && x.FullName.ToLower().Contains(term.ToLower())) ||
            (!string.IsNullOrEmpty(x.Email) && x.Email != null && x.Email.ToLower().Contains(term.ToLower())) ||
            (!string.IsNullOrEmpty(x.UserName) && x.UserName != null && x.UserName.ToLower().Contains(term.ToLower()))
        )
        .OrderBy(x => x.FullName ?? x.Email ?? x.UserName)
        .Take(10)
        .ToListAsync();

    var list = results
        .Select(x => !string.IsNullOrWhiteSpace(x.FullName) ? x.FullName! : (x.Email ?? x.UserName ?? ""))
        .Where(s => !string.IsNullOrWhiteSpace(s))
        .Distinct()
        .ToArray();

    return Json(list);
}
// GET: Tickets
        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            var tickets = await _context.Tickets
                .Include(t => t.Project)
                .AsNoTracking()
                .ToListAsync();
            return View(tickets);
        }

        // GET: Tickets/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var ticket = await _context.Tickets
                .Include(t => t.Project)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);
            if (ticket == null) return NotFound();

            return View(ticket);
        }

        // GET: Tickets/Create
        [Authorize(Roles = "Admin,Reporter,Developer")]
        public IActionResult Create()
        {
            ViewData["ProjectId"] = new SelectList(_context.Projects, "Id", "Name");
            ViewData["SprintId"] = new SelectList(_context.Sprints, "Id", "Name");
            ViewData["AssignedToUserId"] = new SelectList(_context.Users, "Id", "Id");
            ViewData["CreatedByUserId"] = new SelectList(_context.Users, "Id", "Id");

            return View();
        }

        // POST: Tickets/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Reporter,Developer")]
        public async Task<IActionResult> Create([Bind("Title,Description,Status,Priority,ProjectId,AssignedToUserId,AffectedUser,AlternateContact,Classification")] Ticket ticket)
        {
            // protect against null model binding
            if (ticket == null)
            {
                // return bad request for API/AJAX or re-render create view for form posts
                if (IsAjaxRequest(Request))
                    return BadRequest(new { errors = new { Ticket = s_invalidTicketData } });
                return BadRequest();
            }
            // Project is optional in this app; allow creating tickets without selecting a project.
            if (ticket.ProjectId == 0)
                ticket.ProjectId = null;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Forbid();

            ticket.CreatedByUserId = userId;
            ticket.Description = NormalizeDescription(ticket.Description);
            ticket.Status = AutoUpdateStatusForWork(ticket.Status, ticket.AssignedToUserId, userId);
            ticket.LastModifiedAt = DateTimeOffset.UtcNow;
if (ModelState.IsValid)
            {
                _context.Add(ticket);
                await _context.SaveChangesAsync();

                await _audit.LogAsync("Ticket", ticket.Id, "Created", userId, $"Title='{ticket.Title}', Status='{ticket.Status}', Priority='{ticket.Priority}'");
                await _notify.NotifyAssignedAsync(ticket.Id, ticket.AssignedToUserId, userId);
                await _hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);

                // If this was an AJAX quick-create, return JSON so the client can stay on the page
                if (IsAjaxRequest(Request))
                {
                    return new JsonResult(new { success = true, message = "Ticket created.", id = ticket.Id });
                }

                return RedirectToAction(nameof(Index));
            }

            // Ensure null-safety when building ModelState errors for AJAX
            if (IsAjaxRequest(Request))
            {
                var errors = ModelState
                    .Where(kv => kv.Value != null && kv.Value.Errors != null && kv.Value.Errors.Count > 0)
                    .ToDictionary(kv => kv.Key, kv => kv.Value!.Errors
                        .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? (e.Exception?.Message ?? string.Empty) : e.ErrorMessage)
                        .Where(s => !string.IsNullOrEmpty(s)).ToArray());

                return BadRequest(new { errors });
            }

            return View(ticket);
        }

        // GET: Tickets/Edit/5
        [Authorize(Roles = "Admin,Developer")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket == null) return NotFound();
            return View(ticket);
        }

        // POST: Tickets/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Developer")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Title,Description,Status,Priority,ProjectId,AssignedToUserId,CreatedByUserId,CreatedAt")] Ticket ticket)
        {
            if (id != ticket.Id) return NotFound();

            if (ModelState.IsValid)
            {
                TicketStatus? oldStatus = null;
                string? oldAssignee = null;

                var existing = await _context.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == ticket.Id);
                if (existing != null)
                {
                    oldStatus = existing.Status;
                    oldAssignee = existing.AssignedToUserId;
                }

                try
                {
                    var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                    ticket.Description = NormalizeDescription(ticket.Description);
                    ticket.Status = AutoUpdateStatusForWork(ticket.Status, ticket.AssignedToUserId, userId);
                    ticket.LastModifiedAt = DateTimeOffset.UtcNow;
                    _context.Update(ticket);
                    await _context.SaveChangesAsync();

                    await _audit.LogAsync("Ticket", ticket.Id, "Updated", userId, $"Status='{ticket.Status}', Priority='{ticket.Priority}', AssignedToUserId='{ticket.AssignedToUserId}'");

                    if (oldAssignee != ticket.AssignedToUserId)
                        await _notify.NotifyAssignedAsync(ticket.Id, ticket.AssignedToUserId, userId);

                    if (oldStatus.HasValue && oldStatus.Value != ticket.Status)
                        await _notify.NotifyStatusChangedAsync(ticket.Id, oldStatus.Value, ticket.Status, userId);

                    await _hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!TicketExists(ticket.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(ticket);
        }

        private static string? NormalizeDescription(string? description)
        {
            if (string.IsNullOrWhiteSpace(description))
                return description;

            var trimmed = description.Trim();
            var match = PublicTicketSystem.Utilities.RegexHelpers.OuterParagraphRegex().Match(trimmed);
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

        // GET: Tickets/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var ticket = await _context.Tickets
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);
            if (ticket == null) return NotFound();

            return View(ticket);
        }

        // POST: Tickets/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var ctx = new
            {
                User = User?.Identity?.Name,
                UserId = userId,
                RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(),
                Path = HttpContext?.Request?.Path.Value,
                TimeUtc = DateTime.UtcNow
            };

            var result = await _safeDelete.SafeDeleteTicketAsync(id, userId, ctx);

            if (result.NotFound) return NotFound();

            if (result.Aborted)
            {
                TempData["StatusMessage"] = result.Message;
                return RedirectToAction(nameof(Index));
            }

            if (!result.Success)
                return StatusCode(500);

            try { await _hub.Clients.All.SendAsync("TicketUpdated", id); } catch { }

            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        // POST: Tickets/DeleteAjax
        // Used by UI to delete a ticket without forcing a full page reload.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteAjax(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var ctx = new
            {
                User = User?.Identity?.Name,
                UserId = userId,
                RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(),
                Path = HttpContext?.Request?.Path.Value,
                TimeUtc = DateTime.UtcNow,
                Mode = "Ajax"
            };

            var result = await _safeDelete.SafeDeleteTicketAsync(id, userId, ctx);
            if (result.NotFound) return new JsonResult(new { success = false, notFound = true, message = result.Message });
            if (result.Aborted) return new JsonResult(new { success = false, aborted = true, message = result.Message });
            if (!result.Success) return StatusCode(500, new { success = false, message = result.Message });

            try { await _hub.Clients.All.SendAsync("TicketUpdated", id); } catch { }
            return new JsonResult(new { success = true, message = result.Message, id });
        }



        // POST: Tickets/UpdateStatus
        [HttpPost]
        [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> UpdateStatus([FromBody] UpdateStatusRequest request)
        {
            if (request is null || request.TicketId <= 0)
                return BadRequest();

            if (!Enum.TryParse<TicketStatus>(request.Status, out var newStatus))
                return BadRequest();

            var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == request.TicketId);
            if (ticket == null)
                return NotFound();

            var oldStatus = ticket.Status;
            if (oldStatus == newStatus)
                return Ok();

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            ticket.Status = newStatus;

            await _context.SaveChangesAsync();

            await _audit.LogAsync("Ticket", ticket.Id, "Updated", userId, $"Status='{ticket.Status}'");
            await _notify.NotifyStatusChangedAsync(ticket.Id, oldStatus, newStatus, userId);
            await _hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);

            return Ok();
        }

        public class UpdateStatusRequest
        {
            public int TicketId { get; set; }
            public string Status { get; set; } = string.Empty;
        }

        private bool TicketExists(int id)
        {
            return _context.Tickets.Any(e => e.Id == id);
        }
    }
}
