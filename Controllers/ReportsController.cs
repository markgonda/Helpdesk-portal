using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using PublicTicketSystem.Models.ViewModels;

namespace PublicTicketSystem.Controllers
{
    [Authorize]
    public class ReportsController(ApplicationDbContext db) : Controller
    {
        private readonly ApplicationDbContext _db = db;

        public async Task<IActionResult> Index()
        {
            var now = DateTimeOffset.UtcNow;
            var since = now.AddDays(-29).Date;

            var tickets = await _db.Tickets.AsNoTracking().ToListAsync();
            var articles = await _db.KnowledgeArticles.AsNoTracking().ToListAsync();

            var model = new AnalyticsDashboardViewModel
            {
                TotalTickets = tickets.Count,
                OpenTickets = tickets.Count(t => t.Status != TicketStatus.Resolved),
                ResolvedTickets = tickets.Count(t => t.Status == TicketStatus.Resolved),
                TotalArticles = articles.Count,
                TicketsCreatedLast30Days = tickets.Count(t => t.CreatedAt.UtcDateTime.Date >= since)
            };

            model.ResolutionRatePercent = model.TotalTickets == 0 ? 0 : Math.Round((double)model.ResolvedTickets / model.TotalTickets * 100, 1);

            var resolvedWithActivity = tickets
                .Where(t => t.Status == TicketStatus.Resolved && t.LastModifiedAt > t.CreatedAt)
                .Select(t => (t.LastModifiedAt - t.CreatedAt).TotalHours)
                .ToList();
            model.AvgHoursToResolve = resolvedWithActivity.Count == 0 ? 0 : Math.Round(resolvedWithActivity.Average(), 1);

            for (var i = 0; i < 30; i++)
            {
                var day = since.AddDays(i);
                var next = day.AddDays(1);
                model.TrendLabels.Add(day.ToString("MMM d"));
                model.CreatedTrend.Add(tickets.Count(t => t.CreatedAt.UtcDateTime >= day && t.CreatedAt.UtcDateTime < next));
                model.ResolvedTrend.Add(tickets.Count(t => t.Status == TicketStatus.Resolved && t.LastModifiedAt.UtcDateTime >= day && t.LastModifiedAt.UtcDateTime < next));
            }

            model.PriorityLabels = Enum.GetNames<TicketPriority>().ToList();
            model.PriorityCounts = Enum.GetValues<TicketPriority>().Select(p => tickets.Count(t => t.Priority == p)).ToList();

            model.StatusLabels = new[] { "Active", "In Progress", "Resolved" }.ToList();
            model.StatusCounts = new[]
            {
                tickets.Count(t => t.Status == TicketStatus.Active),
                tickets.Count(t => t.Status == TicketStatus.InProgress),
                tickets.Count(t => t.Status == TicketStatus.Resolved)
            }.ToList();

            model.CategoryLabels = articles
                .GroupBy(a => string.IsNullOrWhiteSpace(a.Category) ? "Uncategorized" : a.Category!)
                .OrderByDescending(g => g.Count())
                .Take(6)
                .Select(g => g.Key)
                .ToList();
            model.CategoryCounts = model.CategoryLabels
                .Select(label => articles.Count(a => (string.IsNullOrWhiteSpace(a.Category) ? "Uncategorized" : a.Category!) == label))
                .ToList();

            return View(model);
        }

        public async Task<IActionResult> Details(string id)
        {
            return RedirectToAction(nameof(Index), new { focus = id });
        }
    }
}
