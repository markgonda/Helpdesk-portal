using System.Diagnostics;
using PublicTicketSystem.Models;
using Microsoft.AspNetCore.Mvc;
using PublicTicketSystem.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace PublicTicketSystem.Controllers
{

    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _logger = logger;
            _db = db;
            _userManager = userManager;
        }

        // Redirect signed-in users to the ForYou feed; anonymous users see the generic home view
        public async Task<IActionResult> Index()
        {
            if (User?.Identity?.IsAuthenticated == true)
            {
                return Redirect("/Tickets/Index?view=team&home=true");
            }

            return View();
        }

        // For you feed: Worked on, Viewed, Assigned to me, Starred
        public async Task<IActionResult> ForYou()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var model = new ForYouViewModel();

            if (!string.IsNullOrEmpty(userId))
            {
                // Tickets the user created (worked on)
                model.WorkedOn = (await _db.Tickets
                    .Include(t => t.Project)
                    .Include(t => t.CreatedByUser)
                    .Include(t => t.AssignedToUser)
                    .Where(t => t.CreatedByUserId == userId)
                    .Take(50)
                    .AsNoTracking()
                    .ToListAsync())
                    .OrderByDescending(t => t.CreatedAt)
                    .ThenByDescending(t => t.Id)
                    .Take(50)
                    .ToList();

                // Assigned to me
                model.AssignedToMe = (await _db.Tickets
                    .Include(t => t.Project)
                    .Include(t => t.CreatedByUser)
                    .Include(t => t.AssignedToUser)
                    .Where(t => t.AssignedToUserId == userId)
                    .Take(50)
                    .AsNoTracking()
                    .ToListAsync())
                    .OrderByDescending(t => t.CreatedAt)
                    .ThenByDescending(t => t.Id)
                    .Take(50)
                    .ToList();

                // Viewed: tickets + knowledge articles
                // Tickets: de-dupe by TicketId and keep the most recent view timestamp.
                var recentTicketViewedKeys = (await _db.TicketViews
                    .AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .Select(v => new { v.TicketId, v.ViewedAt })
                    .ToListAsync())
                    .GroupBy(v => v.TicketId)
                    .Select(g => new { Id = g.Key, ViewedAt = g.Max(x => x.ViewedAt) })
                    .OrderByDescending(x => x.ViewedAt)
                    .Take(50)
                    .ToList();

                var recentTicketViewedIds = recentTicketViewedKeys.Select(v => v.Id).ToList();
                var recentTicketViewedMap = recentTicketViewedKeys.ToDictionary(v => v.Id, v => v.ViewedAt);
                var ticketViewed = (await _db.Tickets
                    .AsNoTracking()
                    .Include(t => t.Project)
                    .Where(t => recentTicketViewedIds.Contains(t.Id))
                    .Select(t => new ForYouViewedItem
                    {
                        Kind = "Ticket",
                        EntityId = t.Id,
                        Title = t.Title,
                        Category = t.Project != null ? t.Project.Name : null,
                        ViewedAt = recentTicketViewedMap[t.Id]
                    })
                    .ToListAsync())
                    .OrderByDescending(v => v.ViewedAt)
                    .Take(50)
                    .ToList();

                // Knowledge articles: use AuditLogs entries with Action="Viewed" written by the Knowledge/Details page.
                var recentArticleViewedKeys = (await _db.AuditLogs
                    .AsNoTracking()
                    .Where(a => a.UserId == userId && a.EntityName == "KnowledgeArticle" && a.Action == "Viewed")
                    .Select(a => new { a.EntityId, a.Timestamp })
                    .ToListAsync())
                    .GroupBy(a => a.EntityId)
                    .Select(g => new { Id = g.Key, ViewedAt = g.Max(x => x.Timestamp) })
                    .OrderByDescending(x => x.ViewedAt)
                    .Take(50)
                    .ToList();

                var recentArticleViewedIds = recentArticleViewedKeys.Select(v => v.Id).ToList();
                var recentArticleViewedMap = recentArticleViewedKeys.ToDictionary(v => v.Id, v => v.ViewedAt);
                var articleViewed = (await _db.KnowledgeArticles
                    .AsNoTracking()
                    .Where(a => recentArticleViewedIds.Contains(a.Id))
                    .Select(a => new ForYouViewedItem
                    {
                        Kind = "Article",
                        EntityId = a.Id,
                        Title = a.Title,
                        Category = a.Category,
                        ViewedAt = recentArticleViewedMap[a.Id]
                    })
                    .ToListAsync())
                    .OrderByDescending(v => v.ViewedAt)
                    .Take(50)
                    .ToList();

                model.Viewed = ticketViewed
                    .Concat(articleViewed)
                    .OrderByDescending(v => v.ViewedAt)
                    .Take(50)
                    .ToList();

                var starredIds = (await _db.TicketStars
                    .Where(s => s.UserId == userId)
                    .Select(s => new { s.TicketId, s.StarredAt })
                    .AsNoTracking()
                    .ToListAsync())
                    .OrderByDescending(s => s.StarredAt)
                    .Select(s => s.TicketId)
                    .Distinct()
                    .Take(50)
                    .ToList();

                model.Starred = (await _db.Tickets.Include(t => t.Project).Include(t => t.CreatedByUser).Include(t => t.AssignedToUser)
                    .Where(t => starredIds.Contains(t.Id))
                    .AsNoTracking()
                    .ToListAsync())
                    .OrderByDescending(t => starredIds.IndexOf(t.Id))
                    .ToList();
            }

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}