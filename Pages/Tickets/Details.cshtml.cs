using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using PublicTicketSystem.Services;
using PublicTicketSystem.Utilities;

namespace PublicTicketSystem.Pages.Tickets;

[Authorize]
public class DetailsModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly IAuditService _audit;
    private readonly TicketNotificationService _notify;
    private readonly ISafeDeleteService _safeDelete;

    public DetailsModel(ApplicationDbContext db, IAuditService audit, TicketNotificationService notify, ISafeDeleteService safeDelete)
    {
        _db = db;
        _audit = audit;
        _notify = notify;
        _safeDelete = safeDelete;
    }

    public Ticket? Ticket { get; private set; }

    public string CreatedByDisplay { get; private set; } = "-";
    public string AssignedToDisplay { get; private set; } = "-";

    public SelectList StatusOptions { get; private set; } = default!;
    public SelectList PriorityOptions { get; private set; } = default!;
    public SelectList AssignedUserOptions { get; private set; } = default!;
    public List<TicketComment> Comments { get; private set; } = new();
    public List<TicketAttachment> Attachments { get; private set; } = new();
    public int DisplayTicketId { get; private set; }

    [BindProperty]
    public TicketEditInput Input { get; set; } = new();

    [BindProperty]
    public CommentInput NewComment { get; set; } = new();

    [BindProperty]
    public List<IFormFile> UploadFiles { get; set; } = new();

    public class TicketEditInput
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(4000)]
        public string? Description { get; set; }

        [Required]
        public TicketStatus Status { get; set; } = TicketStatus.Active;

        [Required]
        public TicketPriority Priority { get; set; } = TicketPriority.Medium;

        public string? AssignedToUserId { get; set; }
    }

    public class CommentInput
    {
        [Required]
        [StringLength(4000)]
        public string Content { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        await LoadAsync(id, track: false);
        if (Ticket == null) return NotFound();

        var viewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(viewerId))
        {
            var existingView = await _db.TicketViews.FirstOrDefaultAsync(v => v.UserId == viewerId && v.TicketId == id);
            if (existingView == null)
            {
                _db.TicketViews.Add(new TicketView
                {
                    UserId = viewerId,
                    TicketId = id,
                    ViewedAt = DateTimeOffset.UtcNow
                });
            }
            else
            {
                existingView.ViewedAt = DateTimeOffset.UtcNow;
            }

            await _db.SaveChangesAsync();
        }

        Input = new TicketEditInput
        {
            Title = Ticket.Title,
            Description = NormalizeDescription(Ticket.Description),
            Status = Ticket.Status,
            Priority = Ticket.Priority,
            AssignedToUserId = Ticket.AssignedToUserId
        };

        await BuildSelectListsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(int id)
    {
        await LoadAsync(id, track: true);
        if (Ticket == null) return NotFound();

        await BuildSelectListsAsync();
        if (!ModelState.IsValid)
            return Page();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var oldStatus = Ticket.Status;

        Ticket.Title = Input.Title?.Trim() ?? string.Empty;
        Ticket.Description = NormalizeDescription(Input.Description);
        var oldAssignee = Ticket.AssignedToUserId;
        Ticket.Priority = Input.Priority;
        Ticket.AssignedToUserId = string.IsNullOrWhiteSpace(Input.AssignedToUserId) ? null : Input.AssignedToUserId;
        Ticket.Status = AutoUpdateStatusForWork(Input.Status, Ticket.AssignedToUserId, userId);
        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        await _audit.LogAsync("Ticket", Ticket.Id, "Updated", userId, $"Status='{Ticket.Status}', Priority='{Ticket.Priority}', AssignedToUserId='{Ticket.AssignedToUserId ?? ""}'");
        if (oldStatus != Ticket.Status)
            await _notify.NotifyStatusChangedAsync(Ticket.Id, oldStatus, Ticket.Status, userId);

        TempData["StatusMessage"] = "Ticket updated.";
        return RedirectToPage("/Tickets/Details", new { id });
    }

    public async Task<IActionResult> OnPostResolveAsync(int id)
    {
        await LoadAsync(id, track: true);
        if (Ticket == null) return NotFound();

        await BuildSelectListsAsync();
        if (!ModelState.IsValid)
            return Page();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var oldStatus = Ticket.Status;

        Ticket.Title = Input.Title?.Trim() ?? string.Empty;
        Ticket.Description = NormalizeDescription(Input.Description);
        Ticket.Priority = Input.Priority;
        Ticket.AssignedToUserId = string.IsNullOrWhiteSpace(Input.AssignedToUserId) ? null : Input.AssignedToUserId;
        Ticket.Status = TicketStatus.Resolved;
        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        await _audit.LogAsync("Ticket", Ticket.Id, "Updated", userId, $"Status='{Ticket.Status}', Priority='{Ticket.Priority}'");
        if (oldStatus != Ticket.Status)
            await _notify.NotifyStatusChangedAsync(Ticket.Id, oldStatus, Ticket.Status, userId);

        TempData["StatusMessage"] = "Ticket resolved.";
        return RedirectToPage("/Tickets/Index", new { status = "resolved" });
    }

    public async Task<IActionResult> OnPostCommentAsync(int id)
    {
        await LoadAsync(id, track: true);
        if (Ticket == null) return NotFound();

        Input = new TicketEditInput
        {
            Title = Ticket.Title,
            Description = NormalizeDescription(Ticket.Description),
            Status = Ticket.Status,
            Priority = Ticket.Priority,
            AssignedToUserId = Ticket.AssignedToUserId
        };

        await BuildSelectListsAsync();

        var content = (NewComment.Content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            ModelState.AddModelError("NewComment.Content", "Enter a comment before posting.");
            return Page();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var comment = new TicketComment
        {
            TicketId = id,
            UserId = userId,
            Content = content,
            CreatedAt = DateTime.UtcNow
        };

        _db.TicketComments.Add(comment);
        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        await _audit.LogAsync("Ticket", Ticket.Id, "Commented", userId, content.Length > 250 ? content[..250] : content);
        await _notify.NotifyCommentAddedAsync(Ticket.Id, content.Length > 250 ? content[..250] : content, userId);

        TempData["StatusMessage"] = "Comment added.";
        return RedirectToPage("/Tickets/Details", new { id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!User.IsInRole("Admin")) return Forbid();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var ctx = new
        {
            User = User?.Identity?.Name,
            UserId = userId,
            RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(),
            Path = HttpContext?.Request?.Path.Value,
            TimeUtc = DateTime.UtcNow,
            Mode = "RazorPage"
        };

        var result = await _safeDelete.SafeDeleteTicketAsync(id, userId, ctx);
        TempData["StatusMessage"] = result.Message;

        if (result.NotFound) return NotFound();
        if (result.Aborted) return RedirectToPage("/Tickets/Details", new { id });
        if (!result.Success) return StatusCode(500);

        return RedirectToPage("/Tickets/Index");
    }


    public async Task<IActionResult> OnPostUploadAsync(int id)
    {
        await LoadAsync(id, track: true);
        if (Ticket == null) return NotFound();

        Input = new TicketEditInput
        {
            Title = Ticket.Title,
            Description = NormalizeDescription(Ticket.Description),
            Status = Ticket.Status,
            Priority = Ticket.Priority,
            AssignedToUserId = Ticket.AssignedToUserId
        };

        await BuildSelectListsAsync();

        if (UploadFiles == null || UploadFiles.Count == 0)
        {
            TempData["StatusMessage"] = "Choose at least one file to upload.";
            return RedirectToPage("/Tickets/Details", new { id });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var uploadRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "tickets", id.ToString());
        Directory.CreateDirectory(uploadRoot);

        foreach (var file in UploadFiles.Where(f => f.Length > 0))
        {
            if (file.Length > 10 * 1024 * 1024)
            {
                TempData["StatusMessage"] = $"'{file.FileName}' is larger than 10 MB.";
                return RedirectToPage("/Tickets/Details", new { id });
            }

            var safeName = Path.GetFileName(file.FileName);
            var finalName = $"{Guid.NewGuid():N}_{safeName}";
            var filePath = Path.Combine(uploadRoot, finalName);

            await using var stream = System.IO.File.Create(filePath);
            await file.CopyToAsync(stream);

            _db.TicketAttachments.Add(new TicketAttachment
            {
                TicketId = id,
                FileName = safeName,
                FilePath = $"/uploads/tickets/{id}/{finalName}",
                UploadedByUserId = userId,
                UploadedAt = DateTime.UtcNow
            });
        }

        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;
        Ticket.Status = AutoUpdateStatusForWork(Ticket.Status, Ticket.AssignedToUserId, userId);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ticket", Ticket.Id, "AttachmentUploaded", userId, $"Uploaded {UploadFiles.Count} file(s)");

        TempData["StatusMessage"] = "Attachment uploaded.";
        return RedirectToPage("/Tickets/Details", new { id });
    }

    public async Task<IActionResult> OnGetAttachmentAsync(int id, int attachmentId)
    {
        var attachment = await _db.TicketAttachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == id);
        if (attachment == null) return NotFound();

        var path = attachment.FilePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var physicalPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", path);
        if (!System.IO.File.Exists(physicalPath)) return NotFound();

        return PhysicalFile(physicalPath, "application/octet-stream", attachment.FileName);
    }

    public async Task<IActionResult> OnPostDeleteAttachmentAsync(int id, int attachmentId)
    {
        await LoadAsync(id, track: true);
        if (Ticket == null) return NotFound();

        var attachment = await _db.TicketAttachments.FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == id);
        if (attachment == null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var canDelete = User.IsInRole("Admin") || attachment.UploadedByUserId == userId;
        if (!canDelete) return Forbid();

        var path = attachment.FilePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var physicalPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", path);
        if (System.IO.File.Exists(physicalPath))
        {
            System.IO.File.Delete(physicalPath);
        }

        _db.TicketAttachments.Remove(attachment);
        Ticket.LastModifiedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Ticket", Ticket.Id, "AttachmentDeleted", userId, attachment.FileName);

        TempData["StatusMessage"] = "Attachment removed.";
        return RedirectToPage("/Tickets/Details", new { id });
    }

    private async Task LoadAsync(int id, bool track)
    {
        var q = _db.Tickets
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Where(t => t.Id == id);

        Ticket = track
            ? await q.FirstOrDefaultAsync()
            : await q.AsNoTracking().FirstOrDefaultAsync();

        CreatedByDisplay = FormatUser(Ticket?.CreatedByUser, fallbackId: Ticket?.CreatedByUserId);
        AssignedToDisplay = Ticket?.AssignedToUserId == null
            ? "-"
            : FormatUser(Ticket?.AssignedToUser, fallbackId: Ticket?.AssignedToUserId);

        Comments = Ticket == null
            ? new List<TicketComment>()
            : (await _db.TicketComments
                .AsNoTracking()
                .Where(c => c.TicketId == id)
                .Include(c => c.User)
                .ToListAsync())
                .OrderByDescending(c => c.CreatedAt)
                .ThenByDescending(c => c.Id)
                .ToList();

        Attachments = Ticket == null
            ? new List<TicketAttachment>()
            : (await _db.TicketAttachments
                .AsNoTracking()
                .Where(a => a.TicketId == id)
                .Include(a => a.UploadedByUser)
                .ToListAsync())
                .OrderByDescending(a => a.UploadedAt)
                .ThenByDescending(a => a.Id)
                .ToList();

        DisplayTicketId = Ticket == null
            ? 0
            : await _db.Tickets.AsNoTracking().CountAsync(t => t.Id <= Ticket.Id);
    }

    private async Task BuildSelectListsAsync()
    {
        StatusOptions = new SelectList(new[]
        {
            new { Value = TicketStatus.Active, Text = "Active" },
            new { Value = TicketStatus.InProgress, Text = "In Progress" },
            new { Value = TicketStatus.Resolved, Text = "Resolved" }
        }, "Value", "Text", Input.Status);

        PriorityOptions = new SelectList(Enum.GetValues<TicketPriority>().Select(v => new { Value = (int)v, Text = v.ToString() }), "Value", "Text", (int)Input.Priority);

        var users = await _db.Users.AsNoTracking()
            .OrderBy(u => u.UserName)
            .Select(u => new
            {
                u.Id,
                u.UserName,
                u.FullName,
                u.FirstName,
                u.LastName
            })
            .ToListAsync();

        var options = users.Select(u =>
        {
            var name = string.IsNullOrWhiteSpace(u.FullName)
                ? ($"{u.FirstName} {u.LastName}".Trim())
                : u.FullName!;

            if (string.IsNullOrWhiteSpace(name))
                name = u.UserName ?? "(unknown)";

            return new { Value = u.Id, Text = name };
        }).ToList();

        options.Insert(0, new { Value = "", Text = "-- Unassigned --" });
        AssignedUserOptions = new SelectList(options, "Value", "Text", Input.AssignedToUserId);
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

    public string FormatCommentUser(TicketComment comment) => FormatUser(comment.User, comment.UserId);
    public string FormatAttachmentUser(TicketAttachment attachment) => FormatUser(attachment.UploadedByUser, attachment.UploadedByUserId);

    private static string FormatUser(ApplicationUser? user, string? fallbackId)
    {
        if (user == null)
            return string.IsNullOrEmpty(fallbackId) ? "-" : fallbackId;

        var first = (user.FirstName ?? string.Empty).Trim();
        var last = (user.LastName ?? string.Empty).Trim();
        var full = (first + " " + last).Trim();
        if (!string.IsNullOrEmpty(full)) return full;

        return string.IsNullOrEmpty(user.UserName) ? (fallbackId ?? "-") : user.UserName;
    }
}
