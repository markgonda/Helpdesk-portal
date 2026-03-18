using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Pages.ForYou
{
    [AllowAnonymous]
    public class IndexModel : PageModel
    {
        private readonly ApplicationDbContext _db;

        public IndexModel(ApplicationDbContext db)
        {
            _db = db;
        }

        public List<TicketRow> Today { get; private set; } = new();
        public List<TicketRow> Older { get; private set; } = new();
        public List<TicketRow> AssignedToMe { get; private set; } = new();
        public List<TicketRow> Starred { get; private set; } = new();
        public List<ViewedRow> Viewed { get; private set; } = new();
        public List<BoardRow> Boards { get; private set; } = new();

        public async Task OnGetAsync(string? tab = null)
        {
            ActiveTab = string.IsNullOrWhiteSpace(tab) ? "workedon" : tab;

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var now = DateTimeOffset.Now;

            if (string.IsNullOrEmpty(userId))
                return;

            var starredTicketIds = (await _db.TicketStars
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => new { s.TicketId, s.StarredAt })
                .ToListAsync())
                .OrderByDescending(s => s.StarredAt)
                .Select(s => s.TicketId)
                .Distinct()
                .ToList();

            // Worked on: show tickets created by the user (simple + useful)
            var myTickets = (await _db.Tickets
                .AsNoTracking()
                .Where(t => t.CreatedByUserId == userId)
                .Take(50)
                .Select(t => new TicketRow
                {
                    Id = t.Id,
                    Title = t.Title,
                    CreatedAt = t.CreatedAt,
                    Priority = t.Priority,
                    Status = t.Status,
                    ProjectName = t.Project != null ? t.Project.Name : null
                })
                .ToListAsync())
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(50)
                .ToList();

            Today = myTickets
                .Where(t => t.CreatedAt.Date == now.Date)
                .Select(t => t.WithMeta("Created", starredTicketIds.Contains(t.Id)))
                .ToList();

            Older = myTickets
                .Where(t => t.CreatedAt.Date != now.Date)
                .Select(t => t.WithMeta("Updated", starredTicketIds.Contains(t.Id)))
                .ToList();

            AssignedToMe = (await _db.Tickets
                .AsNoTracking()
                .Where(t => t.AssignedToUserId == userId && t.Status != TicketStatus.Resolved)
                .Take(50)
                .Select(t => new TicketRow
                {
                    Id = t.Id,
                    Title = t.Title,
                    CreatedAt = t.CreatedAt,
                    Priority = t.Priority,
                    Status = t.Status,
                    AssigneeUserName = t.AssignedToUser != null ? t.AssignedToUser.UserName : null,
                    ProjectName = t.Project != null ? t.Project.Name : null,
                    IsStarred = starredTicketIds.Contains(t.Id)
                })
                .ToListAsync())
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(50)
                .ToList();

            // Viewed (tickets + knowledge articles)
            // Tickets: de-dupe by TicketId and keep the most recent view timestamp.
            var recentTicketViewKeys = (await _db.TicketViews
                .AsNoTracking()
                .Where(v => v.UserId == userId)
                .Select(v => new { v.TicketId, v.ViewedAt })
                .ToListAsync())
                .GroupBy(v => v.TicketId)
                .Select(g => new { Id = g.Key, ViewedAt = g.Max(x => x.ViewedAt) })
                .OrderByDescending(x => x.ViewedAt)
                .Take(50)
                .ToList();

            var recentTicketViewIds = recentTicketViewKeys.Select(v => v.Id).ToList();
            var recentTicketMap = recentTicketViewKeys.ToDictionary(v => v.Id, v => v.ViewedAt);
            var ticketViews = (await _db.Tickets
                .AsNoTracking()
                .Include(t => t.Project)
                .Where(t => recentTicketViewIds.Contains(t.Id))
                .Select(t => new ViewedRow
                {
                    Kind = "Ticket",
                    EntityId = t.Id,
                    Title = t.Title,
                    Category = t.Project != null ? t.Project.Name : null,
                    ViewedAt = recentTicketMap[t.Id],
                    IsStarred = starredTicketIds.Contains(t.Id)
                })
                .ToListAsync())
                .OrderByDescending(v => v.ViewedAt)
                .Take(50)
                .ToList();

            // Knowledge articles: use AuditLogs entries with Action="Viewed".
            var recentArticleViewKeys = (await _db.AuditLogs
                .AsNoTracking()
                .Where(a => a.UserId == userId && a.EntityName == "KnowledgeArticle" && a.Action == "Viewed")
                .Select(a => new { a.EntityId, a.Timestamp })
                .ToListAsync())
                .GroupBy(a => a.EntityId)
                .Select(g => new { Id = g.Key, ViewedAt = g.Max(x => x.Timestamp) })
                .OrderByDescending(x => x.ViewedAt)
                .Take(50)
                .ToList();

            var recentArticleIds = recentArticleViewKeys.Select(v => v.Id).ToList();
            var recentArticleMap = recentArticleViewKeys.ToDictionary(v => v.Id, v => v.ViewedAt);
            var articleViews = (await _db.KnowledgeArticles
                .AsNoTracking()
                .Where(a => recentArticleIds.Contains(a.Id))
                .Select(a => new ViewedRow
                {
                    Kind = "Knowledge",
                    EntityId = a.Id,
                    Title = a.Title,
                    Category = a.Category,
                    ViewedAt = recentArticleMap[a.Id]
                })
                .ToListAsync())
                .OrderByDescending(v => v.ViewedAt)
                .Take(50)
                .ToList();

            Starred = (await _db.Tickets
                .AsNoTracking()
                .Where(t => starredTicketIds.Contains(t.Id))
                .Take(50)
                .Select(t => new TicketRow
                {
                    Id = t.Id,
                    Title = t.Title,
                    CreatedAt = t.CreatedAt,
                    Priority = t.Priority,
                    Status = t.Status,
                    ProjectName = t.Project != null ? t.Project.Name : null,
                    IsStarred = true
                })
                .ToListAsync())
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(50)
                .ToList();

            Boards = await _db.Projects
                .AsNoTracking()
                .OrderBy(p => p.Name)
                .Select(p => new BoardRow
                {
                    ProjectId = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    TotalTickets = _db.Tickets.Count(t => t.ProjectId == p.Id),
                    NewTickets = _db.Tickets.Count(t => t.ProjectId == p.Id && t.Status == TicketStatus.Active),
                    InProgressTickets = _db.Tickets.Count(t => t.ProjectId == p.Id && t.Status == TicketStatus.InProgress),
                    ResolvedTickets = _db.Tickets.Count(t => t.ProjectId == p.Id && t.Status == TicketStatus.Resolved)
                })
                .Where(b => b.TotalTickets > 0)
                .ToListAsync();

            Viewed = ticketViews
                .Concat(articleViews)
                .OrderByDescending(v => v.ViewedAt)
                .Take(50)
                .ToList();
        }

        public string ActiveTab { get; private set; } = "workedon";

        public async Task<Microsoft.AspNetCore.Mvc.IActionResult> OnPostToggleStarAsync(int ticketId, string? tab = null)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToPage(new { tab = tab ?? "starred" });
            }

            var existing = await _db.TicketStars
                .Where(s => s.TicketId == ticketId && s.UserId == userId)
                .ToListAsync();

            if (existing.Count > 0)
            {
                _db.TicketStars.RemoveRange(existing);
            }
            else
            {
                _db.TicketStars.Add(new TicketStar
                {
                    TicketId = ticketId,
                    UserId = userId,
                    StarredAt = DateTimeOffset.UtcNow
                });
            }

            var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId);
            if (ticket != null)
            {
                if (existing.Count > 0)
                {
                    ticket.IsStarred = await _db.TicketStars.AsNoTracking().AnyAsync(s => s.TicketId == ticketId && s.UserId != userId);
                }
                else
                {
                    ticket.IsStarred = true;
                }
            }

            await _db.SaveChangesAsync();
            return RedirectToPage(new { tab = tab ?? "starred" });
        }


        public string GetStatusLabel(TicketStatus status)
        {
            return status switch
            {
                TicketStatus.Active => "Active",
                TicketStatus.InProgress => "In Progress",
                TicketStatus.Resolved => "Resolved",
                _ => status.ToString()
            };
        }

        public string GetStatusBadgeClass(TicketStatus status)
        {
            return status switch
            {
                TicketStatus.Active => "for-you-status-new",
                TicketStatus.InProgress => "for-you-status-progress",
                TicketStatus.Resolved => "for-you-status-resolved",
                _ => ""
            };
        }

        public string FormatViewedAgo(DateTimeOffset viewedAt)
        {
            var now = DateTimeOffset.Now;
            var localViewed = viewedAt.ToLocalTime();
            var delta = now - localViewed;

            if (delta.TotalSeconds < 60) return "Viewed just now";
            if (delta.TotalMinutes < 60) return $"Viewed {Math.Floor(delta.TotalMinutes)} min ago";
            if (delta.TotalHours < 24) return $"Viewed {Math.Floor(delta.TotalHours)} hours ago";
            if (delta.TotalDays < 7) return $"Viewed {Math.Floor(delta.TotalDays)} days ago";

            return $"Viewed {localViewed:MMM d, yyyy}";
        }

        public class TicketRow
        {
            public int Id { get; set; }
            public string Title { get; set; } = "";
            public DateTimeOffset CreatedAt { get; set; }
            public TicketPriority Priority { get; set; }
            public TicketStatus Status { get; set; }

            public string? AssigneeUserName { get; set; }
            public string? ProjectName { get; set; }
            public bool IsStarred { get; set; }

            public string DisplayMeta { get; set; } = "";
            public string RightBadge { get; set; } = "";

            public TicketRow WithMeta(string verb, bool isStarred = false)
            {
                DisplayMeta = !string.IsNullOrWhiteSpace(ProjectName) ? $"{verb} • {ProjectName}" : verb;
                RightBadge = verb;
                IsStarred = isStarred;
                return this;
            }
        }

        public class ViewedRow
        {
            public string Kind { get; set; } = ""; // "Ticket" | "Knowledge"
            public int EntityId { get; set; }
            public string Title { get; set; } = "";
            public string? Category { get; set; }
            public DateTimeOffset ViewedAt { get; set; }
            public bool IsStarred { get; set; }
        }

        public class BoardRow
        {
            public int ProjectId { get; set; }
            public string Name { get; set; } = "";
            public string? Description { get; set; }
            public int TotalTickets { get; set; }
            public int NewTickets { get; set; }
            public int InProgressTickets { get; set; }
            public int ResolvedTickets { get; set; }
        }
    }
}