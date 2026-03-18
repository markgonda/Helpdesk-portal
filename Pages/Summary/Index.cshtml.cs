using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using PublicTicketSystem.Services;
using PublicTicketSystem.Utilities;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PublicTicketSystem.Pages.Summary;

[Authorize]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<IndexModel> _logger;
    private readonly IAuditService _audit;
    private readonly ISafeDeleteService _safeDelete;
    private static readonly JsonSerializerOptions s_jsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, ReferenceHandler = ReferenceHandler.IgnoreCycles };

    public IndexModel(ApplicationDbContext db, ILogger<IndexModel> logger, IAuditService audit, ISafeDeleteService safeDelete)
    {
        _db = db;
        _logger = logger;
        _audit = audit;
        _safeDelete = safeDelete;
    }

    [BindProperty(SupportsGet = true)]
    public int? Month { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? Day { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? Year { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? TzOffsetMinutes { get; set; }

    public List<SelectListItem> MonthOptions { get; set; } = new();
    public List<SelectListItem> DayOptions { get; set; } = new();
    public List<SelectListItem> YearOptions { get; set; } = new();

    public int TotalArticles { get; set; }
    public int TotalTickets { get; set; }
    public int ArticlesOnDateCount { get; set; }
    public int TicketsOnDateCount { get; set; }
    public int OpenedTodayCount { get; set; }
    public int EditedTodayCount { get; set; }

    public List<KnowledgeArticle> ArticlesOnDate { get; set; } = new();
    public List<Ticket> TicketsOnDate { get; set; } = new();

    public List<ArticleSummaryRow> AllArticles { get; set; } = new();
    public List<TicketSummaryRow> AllTickets { get; set; } = new();
    public List<ActivityItem> RecentActivity { get; set; } = new();

    public async Task OnGetAsync()
    {
        MonthOptions = Enumerable.Range(1, 12)
            .Select(m => new SelectListItem { Value = m.ToString(), Text = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(m) })
            .Prepend(new SelectListItem { Value = string.Empty, Text = "Month" })
            .ToList();

        var daysInMonth = 31;
        var currentYear = DateTime.UtcNow.Year;
        try
        {
            if (Month.HasValue && Year.HasValue)
                daysInMonth = DateTime.DaysInMonth(Year.Value, Month.Value);
            else if (Month.HasValue)
                daysInMonth = DateTime.DaysInMonth(currentYear, Month.Value);
        }
        catch
        {
            daysInMonth = 31;
        }

        DayOptions = Enumerable.Range(1, daysInMonth)
            .Select(d => new SelectListItem { Value = d.ToString(), Text = d.ToString() })
            .Prepend(new SelectListItem { Value = string.Empty, Text = "Day" })
            .ToList();

        YearOptions = Enumerable.Range(currentYear - 5, 7)
            .Select(y => new SelectListItem { Value = y.ToString(), Text = y.ToString() })
            .Prepend(new SelectListItem { Value = string.Empty, Text = "Year" })
            .ToList();

        try { TotalArticles = await _db.KnowledgeArticles.AsNoTracking().CountAsync(); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Summary: failed to count KnowledgeArticles");
            TempData["DeleteDebug"] = "Summary articles count failed: " + ex.Message;
            TotalArticles = 0;
        }

        try { TotalTickets = await _db.Tickets.AsNoTracking().CountAsync(); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Summary: failed to count Tickets");
            TempData["DeleteDebug"] = "Summary tickets count failed: " + ex.Message;
            TotalTickets = 0;
        }

        ArticlesOnDate = new();
        TicketsOnDate = new();

        if (Month.HasValue && Day.HasValue && Year.HasValue)
        {
            try
            {
                var localMidnight = new DateTime(Year.Value, Month.Value, Day.Value, 0, 0, 0, DateTimeKind.Unspecified);
                var offsetMin = TzOffsetMinutes ?? 0;
                var startUtc = localMidnight.AddMinutes(offsetMin);
                var endUtc = startUtc.AddDays(1);
                var startUtcDto = new DateTimeOffset(startUtc, TimeSpan.Zero);
                var endUtcDto = new DateTimeOffset(endUtc, TimeSpan.Zero);

                ArticlesOnDate = (await _db.KnowledgeArticles.AsNoTracking()
                    .Where(a => a.CreatedAt >= startUtcDto && a.CreatedAt < endUtcDto)
                    .ToListAsync())
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .ToList();

                TicketsOnDate = (await _db.Tickets.AsNoTracking()
                    .Where(t => t.CreatedAt >= startUtcDto && t.CreatedAt < endUtcDto)
                    .ToListAsync())
                    .OrderByDescending(t => t.CreatedAt)
                    .ThenByDescending(t => t.Id)
                    .ToList();

                ArticlesOnDateCount = ArticlesOnDate.Count;
                TicketsOnDateCount = TicketsOnDate.Count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Summary: date filter failed");
                ArticlesOnDateCount = 0;
                TicketsOnDateCount = 0;
                ArticlesOnDate = new();
                TicketsOnDate = new();
            }
        }

        await LoadDashboardDataAsync();
    }

    private async Task LoadDashboardDataAsync()
    {
        try
        {
            var articles = await _db.KnowledgeArticles.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
            var tickets = await _db.Tickets.AsNoTracking().OrderBy(t => t.Id).ToListAsync();

            var nowUtc = DateTimeOffset.UtcNow;
            var startOfTodayUtc = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);

            var articleIds = articles.Select(a => a.Id).ToList();
            var ticketIds = tickets.Select(t => t.Id).ToList();

            var articleAuditLogs = articleIds.Count == 0
                ? new List<AuditLog>()
                : await _db.AuditLogs.AsNoTracking()
                    .Where(a => a.EntityName == "KnowledgeArticle" && articleIds.Contains(a.EntityId) && (a.Action == "Viewed" || a.Action == "Updated" || a.Action == "Created"))
                    .ToListAsync();

            var ticketAuditLogs = ticketIds.Count == 0
                ? new List<AuditLog>()
                : await _db.AuditLogs.AsNoTracking()
                    .Where(a => a.EntityName == "Ticket" && ticketIds.Contains(a.EntityId) && (a.Action == "Updated" || a.Action == "Created"))
                    .ToListAsync();

            var ticketViews = ticketIds.Count == 0
                ? new List<TicketView>()
                : await _db.TicketViews.AsNoTracking()
                    .Where(v => ticketIds.Contains(v.TicketId))
                    .ToListAsync();

            var latestArticleViewed = articleAuditLogs.Where(a => a.Action == "Viewed")
                .GroupBy(a => a.EntityId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Timestamp).First());

            var latestArticleEdited = articleAuditLogs.Where(a => a.Action == "Updated")
                .GroupBy(a => a.EntityId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Timestamp).First());

            var latestTicketEdited = ticketAuditLogs.Where(a => a.Action == "Updated")
                .GroupBy(a => a.EntityId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Timestamp).First());

            var latestTicketViewed = ticketViews
                .GroupBy(v => v.TicketId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ViewedAt).First());

            var userIds = articleAuditLogs.Select(a => a.UserId)
                .Concat(ticketAuditLogs.Select(a => a.UserId))
                .Concat(ticketViews.Select(v => v.UserId))
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct()
                .ToList();

            var userDisplayNames = userIds.Count == 0
                ? new Dictionary<string, string>()
                : await _db.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => !string.IsNullOrWhiteSpace(u.FullName)
                        ? u.FullName!
                        : (!string.IsNullOrWhiteSpace(u.Email)
                            ? u.Email!
                            : (!string.IsNullOrWhiteSpace(u.UserName) ? u.UserName! : u.Id)));

            AllArticles = articles.Select(a =>
            {
                latestArticleEdited.TryGetValue(a.Id, out var articleEditedLog);
                latestArticleViewed.TryGetValue(a.Id, out var articleViewedLog);

                return new ArticleSummaryRow
                {
                    Id = a.Id,
                    DisplayId = articles.Count(x => x.Id <= a.Id),
                    Title = a.Title,
                    Category = string.IsNullOrWhiteSpace(a.Category) ? "Uncategorized" : a.Category!,
                    CreatedAt = a.CreatedAt,
                    LastEditedAt = articleEditedLog?.Timestamp,
                    LastEditedBy = ResolveUserName(articleEditedLog?.UserId, userDisplayNames),
                    LastOpenedAt = articleViewedLog?.Timestamp,
                    LastOpenedBy = ResolveUserName(articleViewedLog?.UserId, userDisplayNames)
                };
            }).ToList();

            AllTickets = tickets.Select(t =>
            {
                latestTicketEdited.TryGetValue(t.Id, out var ticketEditedLog);
                latestTicketViewed.TryGetValue(t.Id, out var ticketViewed);

                return new TicketSummaryRow
                {
                    Id = t.Id,
                    DisplayId = tickets.Count(x => x.Id <= t.Id),
                    Title = t.Title,
                    Status = t.Status,
                    CreatedAt = t.CreatedAt,
                    LastEditedAt = ticketEditedLog?.Timestamp ?? t.LastModifiedAt,
                    LastEditedBy = ResolveUserName(ticketEditedLog?.UserId, userDisplayNames, ticketEditedLog == null ? "System" : null),
                    LastOpenedAt = ticketViewed?.ViewedAt,
                    LastOpenedBy = ResolveUserName(ticketViewed?.UserId, userDisplayNames)
                };
            }).ToList();

            OpenedTodayCount = articleAuditLogs.Count(a => a.Action == "Viewed" && a.Timestamp >= startOfTodayUtc)
                + ticketViews.Count(v => v.ViewedAt >= startOfTodayUtc);

            EditedTodayCount = articleAuditLogs.Count(a => a.Action == "Updated" && a.Timestamp >= startOfTodayUtc)
                + ticketAuditLogs.Count(a => a.Action == "Updated" && a.Timestamp >= startOfTodayUtc);

            var activity = new List<ActivityItem>();

            activity.AddRange(articleAuditLogs.Select(log => new ActivityItem
            {
                Kind = "Article",
                EntityId = log.EntityId,
                Title = articles.FirstOrDefault(a => a.Id == log.EntityId)?.Title ?? $"Article #{log.EntityId}",
                Action = log.Action,
                At = log.Timestamp,
                UserName = ResolveUserName(log.UserId, userDisplayNames)
            }));

            activity.AddRange(ticketAuditLogs.Select(log => new ActivityItem
            {
                Kind = "Ticket",
                EntityId = log.EntityId,
                Title = tickets.FirstOrDefault(t => t.Id == log.EntityId)?.Title ?? $"Ticket #{log.EntityId}",
                Action = log.Action,
                At = log.Timestamp,
                UserName = ResolveUserName(log.UserId, userDisplayNames, log.Action == "Created" ? "System" : null)
            }));

            activity.AddRange(ticketViews.Select(view => new ActivityItem
            {
                Kind = "Ticket",
                EntityId = view.TicketId,
                Title = tickets.FirstOrDefault(t => t.Id == view.TicketId)?.Title ?? $"Ticket #{view.TicketId}",
                Action = "Viewed",
                At = view.ViewedAt,
                UserName = ResolveUserName(view.UserId, userDisplayNames)
            }));

            RecentActivity = activity
                .OrderByDescending(a => a.At)
                .Take(12)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Summary: failed to load dashboard data");
            TempData["DeleteDebug"] = "Summary dashboard failed: " + ex.Message;
            AllArticles = new();
            AllTickets = new();
            RecentActivity = new();
        }
    }

    private object SummaryRouteValues() => new { Month, Day, Year, TzOffsetMinutes };

    public async Task<IActionResult> OnPostDeleteArticleAsync(int id)
    {
        var userName = User?.Identity?.Name ?? "(unknown)";
        var userId = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var remoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString();
        var path = HttpContext?.Request?.Path.Value;

        var ctx = new { User = userName, UserId = userId, RemoteIp = remoteIp, Path = path, TimeUtc = DateTime.UtcNow };
        var result = await _safeDelete.SafeDeleteArticleAsync(id, userId, ctx);

        if (result.NotFound) return NotFound();
        TempData["StatusMessage"] = result.Message;
        if (result.Aborted) TempData["DeleteDebug"] = result.Message;
        if (!result.Success && !result.Aborted) return StatusCode(500);
        return RedirectToPage("./Index", SummaryRouteValues());
    }

    public async Task<IActionResult> OnPostDeleteTicketAsync(int id)
    {
        var userName = User?.Identity?.Name ?? "(unknown)";
        var userId = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var remoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString();
        var path = HttpContext?.Request?.Path.Value;

        var ctx = new { User = userName, UserId = userId, RemoteIp = remoteIp, Path = path, TimeUtc = DateTime.UtcNow };
        var result = await _safeDelete.SafeDeleteTicketAsync(id, userId, ctx);

        if (result.NotFound) return NotFound();
        TempData["StatusMessage"] = result.Message;
        if (result.Aborted) TempData["DeleteDebug"] = result.Message;
        if (!result.Success && !result.Aborted) return StatusCode(500);
        return RedirectToPage("./Index", SummaryRouteValues());
    }

    public async Task<IActionResult> OnPostDeleteArticleAjaxAsync(int id, int? month, int? day, int? year, int? tzOffsetMinutes)
    {
        Month = month; Day = day; Year = year; TzOffsetMinutes = tzOffsetMinutes;
        var userName = User?.Identity?.Name ?? "(unknown)";
        var userId = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var ctx = new { User = userName, UserId = userId, RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(), Path = HttpContext?.Request?.Path.Value, TimeUtc = DateTime.UtcNow, Mode = "Ajax" };

        var result = await _safeDelete.SafeDeleteArticleAsync(id, userId, ctx);
        return new JsonResult(new { success = result.Success, aborted = result.Aborted, notFound = result.NotFound, message = result.Message, route = SummaryRouteValues() });
    }

    public async Task<IActionResult> OnPostDeleteTicketAjaxAsync(int id, int? month, int? day, int? year, int? tzOffsetMinutes)
    {
        Month = month; Day = day; Year = year; TzOffsetMinutes = tzOffsetMinutes;
        var userName = User?.Identity?.Name ?? "(unknown)";
        var userId = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var ctx = new { User = userName, UserId = userId, RemoteIp = HttpContext?.Connection?.RemoteIpAddress?.ToString(), Path = HttpContext?.Request?.Path.Value, TimeUtc = DateTime.UtcNow, Mode = "Ajax" };

        var result = await _safeDelete.SafeDeleteTicketAsync(id, userId, ctx);
        return new JsonResult(new { success = result.Success, aborted = result.Aborted, notFound = result.NotFound, message = result.Message, route = SummaryRouteValues() });
    }

    private static string ResolveUserName(string? id, IReadOnlyDictionary<string, string> userDisplayNames, string? fallback = null)
    {
        if (!string.IsNullOrWhiteSpace(id) && userDisplayNames.TryGetValue(id, out var displayName) && !string.IsNullOrWhiteSpace(displayName))
            return displayName;

        if (!string.IsNullOrWhiteSpace(fallback)) return fallback;
        return "—";
    }

    public string FormatDateTime(DateTimeOffset? value) => value?.ToLocalTime().ToString("MMM d, yyyy h:mm tt") ?? "—";

    public string FormatRelative(DateTimeOffset? value)
    {
        if (value == null) return "No activity yet";

        var delta = DateTimeOffset.Now - value.Value.ToLocalTime();
        if (delta.TotalSeconds < 60) return "just now";
        if (delta.TotalMinutes < 60) return $"{Math.Floor(delta.TotalMinutes)} min ago";
        if (delta.TotalHours < 24) return $"{Math.Floor(delta.TotalHours)} hours ago";
        if (delta.TotalDays < 7) return $"{Math.Floor(delta.TotalDays)} days ago";
        return value.Value.ToLocalTime().ToString("MMM d, yyyy");
    }

    public string GetActivityLabel(string action) => action switch
    {
        "Viewed" => "opened",
        "Updated" => "edited",
        "Created" => "created",
        _ => action.ToLowerInvariant()
    };

    public sealed class ArticleSummaryRow
    {
        public int Id { get; set; }
        public int DisplayId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = "Uncategorized";
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? LastEditedAt { get; set; }
        public string LastEditedBy { get; set; } = "—";
        public DateTimeOffset? LastOpenedAt { get; set; }
        public string LastOpenedBy { get; set; } = "—";
    }

    public sealed class TicketSummaryRow
    {
        public int Id { get; set; }
        public int DisplayId { get; set; }
        public string Title { get; set; } = string.Empty;
        public TicketStatus Status { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? LastEditedAt { get; set; }
        public string LastEditedBy { get; set; } = "—";
        public DateTimeOffset? LastOpenedAt { get; set; }
        public string LastOpenedBy { get; set; } = "—";
    }

    public sealed class ActivityItem
    {
        public string Kind { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public DateTimeOffset At { get; set; }
        public string UserName { get; set; } = "—";
    }
}
