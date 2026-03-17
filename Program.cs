using System.Security.Claims;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using PublicTicketSystem.Services;
using PublicTicketSystem.Hubs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using PublicTicketSystem;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using Microsoft.Data.Sqlite;
using System.Net.Sockets;
using System.Data.Common;
using System.Text.RegularExpressions;
using PublicTicketSystem.Utilities;
using Microsoft.AspNetCore.Http;
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var databaseProvider = (builder.Configuration["DatabaseProvider"] ?? "Sqlite").Trim();
var sqliteConnectionString = builder.Configuration.GetConnectionString("SqliteConnection") ?? "Data Source=App_Data/helpdesk-portal.db";
var postgresConnectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
var connectionString = string.Equals(databaseProvider, "Postgres", StringComparison.OrdinalIgnoreCase) || string.Equals(databaseProvider, "PostgreSQL", StringComparison.OrdinalIgnoreCase)
    ? postgresConnectionString
    : sqliteConnectionString;
var usePostgres = string.Equals(databaseProvider, "Postgres", StringComparison.OrdinalIgnoreCase) || string.Equals(databaseProvider, "PostgreSQL", StringComparison.OrdinalIgnoreCase);

if (!usePostgres)
{
    var sqliteBuilder = new SqliteConnectionStringBuilder(connectionString);
    if (!string.IsNullOrWhiteSpace(sqliteBuilder.DataSource))
    {
        var fullPath = Path.GetFullPath(sqliteBuilder.DataSource);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}

// Register per-request SQL debug collector so EF can log into it when available
builder.Services.AddScoped<SqlDebugCollector>();

builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
{
    if (usePostgres)
    {
        options.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "ticket_system")
        );
    }
    else
    {
        options.UseSqlite(connectionString);
    }

    // Helpful for debugging only; enables parameter values and detailed errors
    options.EnableSensitiveDataLogging();
    options.EnableDetailedErrors();

    // Wire EF Core command logs to the per-request collector when available
    var collector = sp.GetService<SqlDebugCollector>();
    if (collector != null)
    {
        // Wire EF logging to the per-request collector (no category filter here; the provider also forwards DB.Command messages)
        options.LogTo(collector.Add, Microsoft.Extensions.Logging.LogLevel.Information);
    }
});
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Identity with ApplicationUser and roles
builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        // Users register without an email in the current flow, so allow signing in
        // even when an email has not been confirmed or set.
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Ensure Identity cookie redirects go to the Identity UI pages
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";

    // Needed for external OpenID Connect sign-in on modern browsers (prevents 'Correlation failed')
    options.Cookie.SameSite = SameSiteMode.None;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

    // IMPORTANT: When a request is made via fetch/AJAX, do NOT redirect to a HTML page.
    // Return 401/403 so the JavaScript caller can show a useful message.
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Headers.TryGetValue("X-Requested-With", out var v) && v == "XMLHttpRequest")
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return ctx.Response.WriteAsJsonAsync(new { success = false, message = "You are not signed in." });
        }

        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Headers.TryGetValue("X-Requested-With", out var v) && v == "XMLHttpRequest")
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return ctx.Response.WriteAsJsonAsync(new { success = false, message = "Access denied." });
        }

        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// External sign-in cookie used during the OpenID Connect handshake
builder.Services.ConfigureExternalCookie(options =>
{
    options.Cookie.SameSite = SameSiteMode.None;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

// CookiePolicy middleware settings
builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.MinimumSameSitePolicy = SameSiteMode.None;
    options.Secure = CookieSecurePolicy.Always;
});


builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<ISafeDeleteService, SafeDeleteService>();

// Configure SMTP options from configuration and register SMTP email service
builder.Services.Configure<PublicTicketSystem.Services.Email.SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.Configure<PublicTicketSystem.Services.EmailTicketIntakeOptions>(builder.Configuration.GetSection("EmailIntake"));
builder.Services.AddSingleton<PublicTicketSystem.Services.IEmailService, PublicTicketSystem.Services.Email.SmtpEmailService>();
// Also register the ASP.NET Core Identity IEmailSender so Identity UI uses the SMTP sender
builder.Services.AddTransient<Microsoft.AspNetCore.Identity.UI.Services.IEmailSender, PublicTicketSystem.Services.Email.SmtpEmailSender>();

// SMS sender (Twilio in production, logger fallback in development)
builder.Services.Configure<PublicTicketSystem.Services.Sms.TwilioOptions>(builder.Configuration.GetSection("Twilio"));
builder.Services.AddHttpClient(nameof(PublicTicketSystem.Services.Sms.TwilioSmsSender));
builder.Services.AddTransient<PublicTicketSystem.Services.Sms.ISmsSender>(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PublicTicketSystem.Services.Sms.TwilioOptions>>().Value;
    if (opts.IsConfigured)
    {
        return ActivatorUtilities.CreateInstance<PublicTicketSystem.Services.Sms.TwilioSmsSender>(sp);
    }

    // If not configured, use logger fallback. In production, this will still not leak codes to the UI.
    return ActivatorUtilities.CreateInstance<PublicTicketSystem.Services.Sms.DevSmsSender>(sp);
});
builder.Services.AddScoped<TicketNotificationService>();
builder.Services.AddScoped<TenantResolver>();
builder.Services.AddScoped<TenantContext>();

builder.Services.AddSignalR();

// Support both Razor Pages and MVC controllers with views
builder.Services.AddRazorPages();
// provide access to HttpContext from services and register the document service
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<DocumentPageService>();

// Authorization policies
// Use AddAuthorizationBuilder to construct policies (recommended in recent ASP.NET Core versions)
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("CanEditDocs", policy => policy.RequireAuthenticatedUser());

var app = builder.Build();



// Ensure new Ticket columns exist even if migrations haven't been applied yet.
// This prevents runtime Postgres errors like: column t.AffectedUser does not exist.
static async Task EnsureTicketColumnsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        return;

    try
    {
        await db.Database.ExecuteSqlRawAsync(@"CREATE SCHEMA IF NOT EXISTS ticket_system;");
        await db.Database.ExecuteSqlRawAsync(@"ALTER TABLE IF EXISTS ticket_system.""Tickets"" ADD COLUMN IF NOT EXISTS ""AffectedUser"" character varying(256) NULL;");
        await db.Database.ExecuteSqlRawAsync(@"ALTER TABLE IF EXISTS ticket_system.""Tickets"" ADD COLUMN IF NOT EXISTS ""AlternateContact"" character varying(256) NULL;");
        await db.Database.ExecuteSqlRawAsync(@"ALTER TABLE IF EXISTS ticket_system.""Tickets"" ADD COLUMN IF NOT EXISTS ""Classification"" character varying(64) NOT NULL DEFAULT 'General';");
        await db.Database.ExecuteSqlRawAsync(@"ALTER TABLE IF EXISTS ticket_system.""Tickets"" ADD COLUMN IF NOT EXISTS ""SupportGroup"" character varying(128) NOT NULL DEFAULT 'Help Desk';");
        await db.Database.ExecuteSqlRawAsync(@"ALTER TABLE IF EXISTS ticket_system.""Tickets"" ADD COLUMN IF NOT EXISTS ""LastModifiedAt"" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP;");
    }
    catch
    {
    }
}

static async Task EnsureOrganizationSettingsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    try
    {
        if (db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(@"CREATE SCHEMA IF NOT EXISTS ticket_system;");
        }

        if (!await db.OrganizationSettings.AnyAsync())
        {
            db.OrganizationSettings.AddRange(
                new OrganizationSettings
                {
                    TenantKey = "default",
                    IsDefault = true,
                    OrganizationName = "Helpdesk Portal",
                    HeaderTitle = "Helpdesk Portal",
                    LoginTitle = "Welcome back",
                    LoginSubtitle = "Sign in to manage tickets, knowledge, and team activity from one workspace.",
                    ThemeColor = "#2563eb"
                },
                new OrganizationSettings
                {
                    TenantKey = "acme",
                    Hostnames = "acme.localhost",
                    OrganizationName = "Acme Support",
                    HeaderTitle = "Acme Support Hub",
                    LoginTitle = "Welcome to Acme Support",
                    LoginSubtitle = "A demo tenant showing how the same help desk can serve multiple organizations.",
                    ThemeColor = "#7c3aed"
                });
            await db.SaveChangesAsync();
        }
    }
    catch
    {
    }
}

// Register a global SQL logger provider that forwards DB command messages to the per-request collector
// (only needed in development; safe in production but captures only when collector is present)
var loggerFactory = app.Services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>();
loggerFactory.AddProvider(new PublicTicketSystem.Utilities.SqlLoggerProvider());

// DB fingerprint: log the active provider and a safe connection descriptor at startup.
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var conn = db.Database.GetDbConnection();
    var raw = conn.ConnectionString ?? string.Empty;
    var masked = RegexHelpers.PasswordMaskRegex().Replace(raw, "$1***");
    Console.WriteLine("=== DB DEBUG ===");
    Console.WriteLine($"Provider: {db.Database.ProviderName}");
    Console.WriteLine($"Conn string: {masked}");
    Console.WriteLine("================");
}
catch (Exception ex)
{
    Console.WriteLine($"DB fingerprint scope failed: {ex.Message}");
}

// GeneratedRegex removed; use Regex.Replace with RegexOptions.IgnoreCase for masking.

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();

    // Development-only helper endpoints for KB cleanup/debugging
    app.MapGet("/dev/kb/counts", async (ApplicationDbContext db) =>
    {
        var groups = await db.KnowledgeArticles.AsNoTracking().ToListAsync();
        var byCat = groups.GroupBy(a => a.Category ?? "Uncategorized").ToDictionary(g => g.Key, g => g.Count());
        return Results.Ok(byCat);
    });

    app.MapGet("/dev/kb/list", async (ApplicationDbContext db) =>
    {
        var list = await db.KnowledgeArticles.AsNoTracking()
            .Select(a => new { a.Id, a.Title, Category = (a.Category ?? "Uncategorized"), a.CreatedAt, a.CreatedByUserId })
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();
        return Results.Ok(list);
    });

    app.MapPost("/dev/kb/delete", async (string category, ApplicationDbContext db) =>
    {
        var target = string.IsNullOrEmpty(category) ? "Uncategorized" : category;
        var toDelete = await db.KnowledgeArticles.Where(a => (a.Category ?? "Uncategorized") == target).ToListAsync();
        if (toDelete.Count == 0) return Results.Ok(new { deleted = 0 });
        db.KnowledgeArticles.RemoveRange(toDelete);
        await db.SaveChangesAsync();
        return Results.Ok(new { deleted = toDelete.Count });
    });

    // Development helper: delete KB articles by exact title (trimmed, case-insensitive)
    app.MapPost("/dev/kb/delete-title", async (string title, ApplicationDbContext db) =>
    {
        if (string.IsNullOrWhiteSpace(title)) return Results.BadRequest(new { deleted = 0, error = "title required" });
        var titleTrim = title.Trim();
        // Materialize before performing a case-insensitive comparison using StringComparison (not translatable to SQL)
        var all = await db.KnowledgeArticles.AsNoTracking().ToListAsync();
        var toDelete = all.Where(a => string.Equals((a.Title ?? string.Empty).Trim(), titleTrim, StringComparison.OrdinalIgnoreCase)).ToList();
        if (toDelete.Count == 0) return Results.Ok(new { deleted = 0 });
        db.KnowledgeArticles.RemoveRange(toDelete);
        await db.SaveChangesAsync();
        return Results.Ok(new { deleted = toDelete.Count });
    });
}
else
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseCookiePolicy();

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    using var scope = app.Services.CreateScope();
    var resolver = scope.ServiceProvider.GetRequiredService<TenantResolver>();
    var tenantContext = context.RequestServices.GetRequiredService<TenantContext>();
    try
    {
        var tenant = await resolver.ResolveAsync(context);
        tenantContext.SetCurrent(tenant);
        context.Items["CurrentTenant"] = tenant;
    }
    catch
    {
        tenantContext.SetCurrent(new OrganizationSettings { TenantKey = "default", IsDefault = true, OrganizationName = "Helpdesk Portal" });
    }

    await next();
});

// Ensure the application root redirects to the ForYou controller action so launching the app
// shows the intended 'For you' page instead of other index pages.
app.MapGet("/", () => Results.Redirect("/Summary"));

// Back-compat redirects for older MVC routes that may still appear in bookmarks/ReturnUrl.
// This project is Razor Pages-first, so send these to the Razor Pages dashboard.
app.MapGet("/Home", () => Results.Redirect("/Summary"));
app.MapGet("/Home/Index", () => Results.Redirect("/Summary"));
app.MapGet("/Home/ForYou", () => Results.Redirect("/Summary"));
// Redirect unauthenticated users to Identity login page for non-Identity and non-static requests
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var isAuthenticated = context.User?.Identity?.IsAuthenticated ?? false;

    // Allow Identity area, Knowledge pages, and common static asset folders through
    var allowAnonymous = path.StartsWithSegments("/Identity", StringComparison.OrdinalIgnoreCase)
                         || path.StartsWithSegments("/Knowledge", StringComparison.OrdinalIgnoreCase)
                         || path.StartsWithSegments("/css", StringComparison.OrdinalIgnoreCase)
                         || path.StartsWithSegments("/lib", StringComparison.OrdinalIgnoreCase)
                         || path.StartsWithSegments("/js", StringComparison.OrdinalIgnoreCase)
                         || path.StartsWithSegments("/images", StringComparison.OrdinalIgnoreCase)
                         || path.StartsWithSegments("/favicon.ico", StringComparison.OrdinalIgnoreCase);

    if (!isAuthenticated && !allowAnonymous)
    {
        context.Response.Redirect("/Identity/Account/Login");
        return;
    }

    await next();
});

// Map Razor Pages (do NOT require authorization globally so Identity pages remain accessible)
app.MapRazorPages();

app.MapHub<TicketHub>("/tickethub");

// Minimal APIs for React/front-end usage
var api = app.MapGroup("/api").RequireAuthorization();

// Global search (used by the topbar search typeahead)
api.MapGet("/search", async (string? q, ApplicationDbContext db) =>
{
    var query = (q ?? string.Empty).Trim();
    if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
    {
        return Results.Ok(new { query, tickets = Array.Empty<object>(), articles = Array.Empty<object>() });
    }

    int? idQuery = null;
    if (int.TryParse(query, out var parsed)) idQuery = parsed;

    var ticketsQ = db.Tickets.AsNoTracking();
    if (idQuery.HasValue)
    {
        var queryLower = query.ToLower();
        ticketsQ = ticketsQ.Where(t => t.Id == idQuery.Value
                                       || t.Title.ToLower().Contains(queryLower)
                                       || (t.Description != null && t.Description.ToLower().Contains(queryLower)));
    }
    else
    {
        var queryLower = query.ToLower();
        ticketsQ = ticketsQ.Where(t => t.Title.ToLower().Contains(queryLower)
                                       || (t.Description != null && t.Description.ToLower().Contains(queryLower)));
    }

    var articlesQ = db.KnowledgeArticles.AsNoTracking();
    if (idQuery.HasValue)
    {
        var articleQueryLower = query.ToLower();
        articlesQ = articlesQ.Where(a => a.Id == idQuery.Value
                                         || a.Title.ToLower().Contains(articleQueryLower)
                                         || (a.Category != null && a.Category.ToLower().Contains(articleQueryLower)));
    }
    else
    {
        var articleQueryLower = query.ToLower();
        articlesQ = articlesQ.Where(a => a.Title.ToLower().Contains(articleQueryLower)
                                         || (a.Category != null && a.Category.ToLower().Contains(articleQueryLower)));
    }

    var tickets = await ticketsQ
        .OrderByDescending(t => t.CreatedAt)
        .Take(6)
        .Select(t => new { type = "ticket", id = t.Id, title = t.Title, status = t.Status.ToString() })
        .ToListAsync();

    var articles = await articlesQ
        .OrderByDescending(a => a.CreatedAt)
        .Take(6)
        .Select(a => new { type = "article", id = a.Id, title = a.Title, category = a.Category })
        .ToListAsync();

    return Results.Ok(new { query, tickets, articles });
});

api.MapGet("/projects", async (ApplicationDbContext db) =>
{
    var projects = await db.Projects.AsNoTracking().ToListAsync();
    return Results.Ok(projects);
});

api.MapGet("/tickets", async (ApplicationDbContext db) =>
{
    var tickets = await db.Tickets
        .Include(t => t.Project)
        .AsNoTracking()
        .ToListAsync();
    var dto = tickets.Select(t => TicketDto.FromEntity(t));
    return Results.Ok(dto);
});

api.MapGet("/tickets/{id:int}", async (int id, ApplicationDbContext db) =>
{
    var ticket = await db.Tickets
        .Include(t => t.Project)
        .Include(t => t.Comments).ThenInclude(c => c.User)
        .Include(t => t.Attachments)
        .AsNoTracking()
        .FirstOrDefaultAsync(t => t.Id == id);

    if (ticket is null) return Results.NotFound();

    return Results.Ok(TicketDetailsDto.FromEntity(ticket));
});

api.MapPost("/tickets", async (TicketCreateDto input, HttpContext http, ApplicationDbContext db, IAuditService audit, TicketNotificationService notify, IHubContext<TicketHub> hub) =>
{
    var userId = http.User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
    if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();

    var ticket = new Ticket
    {
        Title = input.Title,
        Description = input.Description,
        Status = input.Status,
        Priority = input.Priority,
        ProjectId = input.ProjectId,
        AssignedToUserId = input.AssignedToUserId,
        SprintId = input.SprintId,
        CreatedByUserId = userId
    };

    db.Tickets.Add(ticket);
    await db.SaveChangesAsync();

    await audit.LogAsync("Ticket", ticket.Id, "Created", userId, $"Title='{ticket.Title}', Status='{ticket.Status}', Priority='{ticket.Priority}'");
    await notify.NotifyAssignedAsync(ticket.Id, ticket.AssignedToUserId, userId);
    await hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);

    return Results.Created($"/api/tickets/{ticket.Id}", TicketDto.FromEntity(ticket));
});

api.MapPut("/tickets/{id:int}", async (int id, TicketUpdateDto input, HttpContext http, ApplicationDbContext db, IAuditService audit, TicketNotificationService notify, IHubContext<TicketHub> hub) =>
{
    var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id);
    if (ticket is null) return Results.NotFound();

    var userId = http.User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);

    var oldStatus = ticket.Status;
    var oldAssignee = ticket.AssignedToUserId;

    ticket.Title = input.Title;
    ticket.Description = input.Description;
    ticket.Priority = input.Priority;
    ticket.Status = input.Status;
    ticket.AssignedToUserId = input.AssignedToUserId;
    ticket.SprintId = input.SprintId;

    await db.SaveChangesAsync();

    await audit.LogAsync("Ticket", ticket.Id, "Updated", userId, $"Status='{ticket.Status}', Priority='{ticket.Priority}', AssignedToUserId='{ticket.AssignedToUserId}'");

    if (oldAssignee != ticket.AssignedToUserId)
        await notify.NotifyAssignedAsync(ticket.Id, ticket.AssignedToUserId, userId);

    if (oldStatus != ticket.Status)
        await notify.NotifyStatusChangedAsync(ticket.Id, oldStatus, ticket.Status, userId);

    await hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);

    return Results.Ok(TicketDto.FromEntity(ticket));
});

api.MapDelete("/tickets/{id:int}", async (int id, HttpContext http, ISafeDeleteService safeDelete, IHubContext<TicketHub> hub) =>
{
    var userId = http.User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
    var ctx = new
    {
        User = http.User?.Identity?.Name,
        UserId = userId,
        RemoteIp = http.Connection.RemoteIpAddress?.ToString(),
        Path = http.Request.Path.Value,
        TimeUtc = DateTime.UtcNow,
        Mode = "Api"
    };

    var result = await safeDelete.SafeDeleteTicketAsync(id, userId, ctx);
    if (result.NotFound) return Results.NotFound(new { success = false, message = result.Message });
    if (result.Aborted) return Results.Conflict(new { success = false, message = result.Message });
    if (!result.Success) return Results.StatusCode(500);

    try { await hub.Clients.All.SendAsync("TicketUpdated", id); } catch { }
    return Results.Ok(new { success = true, message = result.Message });
});

api.MapPost("/tickets/{id:int}/status", async (int id, StatusChangeDto input, HttpContext http, ApplicationDbContext db, IAuditService audit, TicketNotificationService notify, IHubContext<TicketHub> hub) =>
{
    if (!Enum.TryParse<TicketStatus>(input.Status, out var newStatus))
        return Results.BadRequest();

    var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id);
    if (ticket is null) return Results.NotFound();

    var oldStatus = ticket.Status;
    if (oldStatus == newStatus) return Results.Ok();

    var userId = http.User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);

    ticket.Status = newStatus;

    await db.SaveChangesAsync();

    await audit.LogAsync("Ticket", ticket.Id, "Updated", userId, $"Status='{ticket.Status}'");
    await notify.NotifyStatusChangedAsync(ticket.Id, oldStatus, newStatus, userId);
    await hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);

    return Results.Ok();
});

api.MapPost("/tickets/{id:int}/comments", async (int id, CommentCreateDto input, HttpContext http, ApplicationDbContext db, TicketNotificationService notify, IHubContext<TicketHub> hub) =>
{
    if (string.IsNullOrWhiteSpace(input.Content)) return Results.BadRequest();

    var ticketExists = await db.Tickets.AsNoTracking().AnyAsync(t => t.Id == id);
    if (!ticketExists) return Results.NotFound();

    var userId = http.User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
    if (string.IsNullOrEmpty(userId)) return Results.Unauthorized();

    var trimmed = input.Content.Trim();
    var comment = new TicketComment
    {
        TicketId = id,
        UserId = userId,
        Content = trimmed
    };

    db.TicketComments.Add(comment);
    await db.SaveChangesAsync();

    var preview = trimmed.Length <= 200 ? trimmed : trimmed[..200] + "...";
    await notify.NotifyCommentAddedAsync(id, preview, userId);
    await hub.Clients.All.SendAsync("TicketUpdated", id);

    return Results.Created($"/api/tickets/{id}/comments/{comment.Id}", new { comment.Id, comment.Content, comment.UserId, comment.CreatedAt });
});


api.MapPost("/intake/email", async (EmailTicketIntakeRequest input, HttpContext http, ApplicationDbContext db, IAuditService audit, TicketNotificationService notify, IHubContext<TicketHub> hub, Microsoft.Extensions.Options.IOptions<EmailTicketIntakeOptions> intakeOptions) =>
{
    var options = intakeOptions.Value;
    if (!options.Enabled) return Results.NotFound();

    if (!http.Request.Headers.TryGetValue("X-Helpdesk-Key", out var key) || key != options.ApiKey)
        return Results.Unauthorized();

    var sender = (input.From ?? string.Empty).Trim();
    if (!string.IsNullOrWhiteSpace(options.AllowedSenderDomain) && sender.Contains('@'))
    {
        var senderDomain = sender.Split('@').Last();
        if (!string.Equals(senderDomain, options.AllowedSenderDomain, StringComparison.OrdinalIgnoreCase))
            return Results.BadRequest(new { success = false, message = "Sender domain is not allowed." });
    }

    var fallbackProjectId = options.DefaultProjectId > 0 ? options.DefaultProjectId : await db.Projects.AsNoTracking().OrderBy(p => p.Id).Select(p => p.Id).FirstOrDefaultAsync();
    if (fallbackProjectId == 0)
        return Results.BadRequest(new { success = false, message = "Create a project before using email intake." });

    var ticket = new Ticket
    {
        Title = string.IsNullOrWhiteSpace(input.Subject) ? "Email request" : input.Subject.Trim(),
        Description = string.IsNullOrWhiteSpace(input.Body) ? "Imported from email intake." : input.Body.Trim(),
        Status = TicketStatus.Active,
        Priority = input.Priority ?? TicketPriority.Medium,
        ProjectId = input.ProjectId > 0 ? input.ProjectId : fallbackProjectId,
        CreatedByUserId = input.CreatedByUserId ?? string.Empty,
        AffectedUser = sender,
        AlternateContact = sender,
        SupportGroup = "Help Desk"
    };

    db.Tickets.Add(ticket);
    await db.SaveChangesAsync();

    await audit.LogAsync("Ticket", ticket.Id, "CreatedFromEmail", sender, $"Email intake from '{sender}'");
    await hub.Clients.All.SendAsync("TicketUpdated", ticket.Id);
    await hub.Clients.All.SendAsync("TicketEvent", new { type = "email", ticketId = ticket.Id, message = $"New email ticket: {ticket.Title}" });

    return Results.Created($"/api/tickets/{ticket.Id}", new { success = true, ticketId = ticket.Id });
}).AllowAnonymous();

// Seed roles on startup - apply migrations and retry DB connectivity before using Identity stores
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    var db = services.GetRequiredService<ApplicationDbContext>();

    const int maxAttempts = 8;
    var delay = TimeSpan.FromSeconds(3);

    var connDisplay = usePostgres
        ? $"{new NpgsqlConnectionStringBuilder(connectionString).Host}:{new NpgsqlConnectionStringBuilder(connectionString).Port};Database={new NpgsqlConnectionStringBuilder(connectionString).Database};Username={new NpgsqlConnectionStringBuilder(connectionString).Username}"
        : (new SqliteConnectionStringBuilder(connectionString).DataSource ?? "App_Data/helpdesk-portal.db");

    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            logger.LogInformation("Startup attempt {Attempt}/{Max} - checking DB connectivity to {Conn}", attempt, maxAttempts, connDisplay);

            if (usePostgres)
            {
                var csb = new NpgsqlConnectionStringBuilder(connectionString);
                var tcpOk = await ProbeDbTcpAsync(connectionString, logger, TimeSpan.FromSeconds(8));
                if (!tcpOk)
                    throw new InvalidOperationException($"TCP connection to PostgreSQL at {csb.Host}:{csb.Port} failed (probe)");

                await db.Database.MigrateAsync();
            }
            else
            {
                await db.Database.EnsureCreatedAsync();
            }

            // Normalize legacy ticket status values and reset sequences for a clean-start experience.
            // - Some older DBs stored resolved tickets as "Done".
            // - Postgres sequences can remain advanced even after deleting all rows.
            if (usePostgres)
            {
                try
                {
                    await db.Database.ExecuteSqlRawAsync(@"UPDATE ticket_system.""Tickets"" SET ""Status""='Resolved' WHERE ""Status"" IN ('Done','done','DONE');");
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Ticket DB normalization/sequence reset skipped.");
                }
            }

            // deeper check: try to open a connection to distinguish auth vs network errors
            try
            {
                var dbConn = db.Database.GetDbConnection();
                await dbConn.OpenAsync();
                await dbConn.CloseAsync();
                logger.LogInformation("DB connection opened successfully after migrations.");
            }
            catch (Exception openEx)
            {
                logger.LogWarning(openEx, "Failed to open DB connection after migrations; will retry.");
                throw;
            }

            // DB is ready; perform seeding
            await SeedRolesAsync(services);
            await SeedPublicDemoContentAsync(services);
            // KB cleanup is destructive; only run when explicitly enabled via config.
            if (builder.Configuration.GetValue<bool>("KnowledgeBase:CleanupSeededOnStartup"))
            {
                try
                {
                    await RemoveSeededKnowledgeArticlesAsync(services);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "RemoveSeededKnowledgeArticlesAsync failed after successful DB connect");
                }
            }

            break; // success
        }
        catch (Exception ex)
        {
            if (usePostgres && ex is PostgresException pg)
            {
                logger.LogWarning(ex, "Database not ready (attempt {Attempt}/{Max}). {SqlState} {MessageText} (Schema={Schema}, Table={Table}, Detail={Detail}). Retrying in {Delay}.",
                    attempt, maxAttempts, pg.SqlState, pg.MessageText, pg.SchemaName, pg.TableName, pg.Detail, delay);
            }
            else
            {
                logger.LogWarning(ex, "Database not ready (attempt {Attempt}/{Max}). Retrying in {Delay}.", attempt, maxAttempts, delay);
            }
            if (attempt == maxAttempts)
            {
                logger.LogError(ex, "Exceeded maximum attempts to connect to database on startup.");
                throw;
            }
            await Task.Delay(delay);
            delay *= 2; // exponential backoff
        }
    }
}

// Start the web application
await EnsureTicketColumnsAsync(app.Services);
await EnsureOrganizationSettingsAsync(app.Services);

await app.RunAsync();
static async Task RemoveSeededKnowledgeArticlesAsync(IServiceProvider services)
{
    try
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        // Read titles to remove at startup (trimmed, case-insensitive) from configuration
        var config = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILogger<Program>>();

        var seededFromConfig = config.GetSection("SeededKnowledgeArticles").Get<string[]>();
        string[] seededTitles;
        if (seededFromConfig != null && seededFromConfig.Length > 0)
        {
            seededTitles = seededFromConfig;
        }
        else
        {
            seededTitles = ["Sample Knowledge Article"];
        }

        if (seededFromConfig == null || seededFromConfig.Length == 0)
            logger.LogInformation("SeededKnowledgeArticles not configured; using built-in fallback list.");

        logger.LogInformation("SeededKnowledgeArticles configured: {Titles}", string.Join(", ", seededTitles));

        // Materialize articles first to avoid translating StringComparison in LINQ to EF Core SQL.
        var allArticles = await db.KnowledgeArticles.ToListAsync();
        var toDelete = allArticles
            .Where(a => seededTitles.Any(t => string.Equals((a.Title ?? string.Empty).Trim(), t, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (toDelete.Count != 0)
        {
            var matchedTitles = toDelete.Select(a => (a.Title ?? string.Empty).Trim()).Distinct().ToArray();
            logger.LogInformation("Removing {Count} seeded KnowledgeArticles: {Matched}", toDelete.Count, string.Join(", ", matchedTitles));

            db.KnowledgeArticles.RemoveRange(toDelete);
            await db.SaveChangesAsync();
            logger.LogInformation("Removed {Count} seeded KnowledgeArticles from database.", toDelete.Count);
        }
        else
        {
            logger.LogInformation("No seeded KnowledgeArticles matched the configured list.");
        }
    }
    catch (Exception ex)
    {
        // Log and swallow - startup should not fail for cleanup
        Console.WriteLine($"RemoveSeededKnowledgeArticlesAsync error: {ex.Message}");
    }
}


static async Task SeedPublicDemoContentAsync(IServiceProvider services)
{
    var config = services.GetRequiredService<IConfiguration>();
    if (!config.GetValue<bool>("DemoData:SeedOnStartup"))
        return;

    var db = services.GetRequiredService<ApplicationDbContext>();
    var logger = services.GetRequiredService<ILogger<Program>>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

    // Seed demo users first because Ticket.CreatedByUserId has a required FK to AspNetUsers.
    var adminUser = await userManager.FindByEmailAsync("admin@helpdeskportal.demo");
    if (adminUser == null)
    {
        adminUser = new ApplicationUser
        {
            UserName = "admin@helpdeskportal.demo",
            Email = "admin@helpdeskportal.demo",
            FullName = "Demo Admin",
            EmailConfirmed = true
        };
        var createAdmin = await userManager.CreateAsync(adminUser, "DemoAdmin123!");
        if (!createAdmin.Succeeded)
        {
            throw new InvalidOperationException("Failed to create demo admin user: " + string.Join(", ", createAdmin.Errors.Select(e => e.Description)));
        }
    }
    if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
    {
        await userManager.AddToRoleAsync(adminUser, "Admin");
    }

    var agentUser = await userManager.FindByEmailAsync("agent@helpdeskportal.demo");
    if (agentUser == null)
    {
        agentUser = new ApplicationUser
        {
            UserName = "agent@helpdeskportal.demo",
            Email = "agent@helpdeskportal.demo",
            FullName = "Demo Agent",
            EmailConfirmed = true
        };
        var createAgent = await userManager.CreateAsync(agentUser, "DemoAgent123!");
        if (!createAgent.Succeeded)
        {
            throw new InvalidOperationException("Failed to create demo agent user: " + string.Join(", ", createAgent.Errors.Select(e => e.Description)));
        }
    }
    if (!await userManager.IsInRoleAsync(agentUser, "Developer"))
    {
        await userManager.AddToRoleAsync(agentUser, "Developer");
    }

    if (!await db.Projects.AnyAsync())
    {
        db.Projects.Add(new Project { Name = "Internal IT Operations", Description = "Demo project for ticket routing and support workflows." });
        await db.SaveChangesAsync();
    }

    var projectId = await db.Projects.AsNoTracking().OrderBy(p => p.Id).Select(p => p.Id).FirstAsync();

    if (!await db.Tickets.AnyAsync())
    {
        db.Tickets.AddRange(
            new Ticket
            {
                Title = "Unable to access VPN from home",
                Description = "User receives an authentication error when connecting through the corporate VPN client.",
                Priority = TicketPriority.High,
                Status = TicketStatus.Active,
                ProjectId = projectId,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
                LastModifiedAt = DateTimeOffset.UtcNow.AddDays(-2),
                CreatedByUserId = adminUser.Id,
                AssignedToUserId = agentUser.Id,
                AffectedUser = "demo.user@company.test",
                AlternateContact = "demo.user@company.test"
            },
            new Ticket
            {
                Title = "Printer queue stuck on front office device",
                Description = "Main office printer is online but print jobs remain stuck in queue for multiple users.",
                Priority = TicketPriority.Medium,
                Status = TicketStatus.InProgress,
                ProjectId = projectId,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-5),
                LastModifiedAt = DateTimeOffset.UtcNow.AddDays(-1),
                CreatedByUserId = adminUser.Id,
                AssignedToUserId = agentUser.Id,
                AffectedUser = "operations@company.test",
                AlternateContact = "operations@company.test"
            },
            new Ticket
            {
                Title = "Outlook desktop client not syncing",
                Description = "Mailbox loads in webmail but Outlook desktop stopped syncing this morning.",
                Priority = TicketPriority.Low,
                Status = TicketStatus.Resolved,
                ProjectId = projectId,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-10),
                LastModifiedAt = DateTimeOffset.UtcNow.AddDays(-9),
                CreatedByUserId = adminUser.Id,
                AssignedToUserId = agentUser.Id,
                AffectedUser = "sales.rep@company.test",
                AlternateContact = "sales.rep@company.test"
            });
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded demo tickets for public portfolio mode.");
    }

    if (!await db.KnowledgeArticles.AnyAsync())
    {
        db.KnowledgeArticles.AddRange(
            new KnowledgeArticle
            {
                Title = "How to reset your password",
                Category = "Accounts and Access",
                Description = "<p>Go to the login screen, choose <strong>Forgot Password</strong>, enter your email, and follow the reset link.</p>",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-7),
                CreatedByUserId = adminUser.Id
            },
            new KnowledgeArticle
            {
                Title = "Connect to the company VPN",
                Category = "Software and Applications",
                Description = "<p>Open the VPN client, sign in with your username and password, then connect to the default corporate profile.</p>",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-6),
                CreatedByUserId = adminUser.Id
            },
            new KnowledgeArticle
            {
                Title = "Map a network drive",
                Category = "Computer, Device, and Printer Support",
                Description = "<p>Open File Explorer, choose <strong>Map Network Drive</strong>, and enter the shared folder path provided by IT.</p>",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-4),
                CreatedByUserId = string.Empty
            });
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded demo knowledge articles for public portfolio mode.");
    }
}

static async Task SeedRolesAsync(IServiceProvider services)
{
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var logger = services.GetRequiredService<ILogger<Program>>();

    var roles = new[] { "Admin", "Developer", "Reporter" };

    foreach (var role in roles)
    {
        const int roleMaxAttempts = 3;
        var roleDelay = TimeSpan.FromSeconds(1);
        for (int attempt = 1; attempt <= roleMaxAttempts; attempt++)
        {
            try
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var result = await roleManager.CreateAsync(new IdentityRole(role));
                    if (!result.Succeeded)
                        logger.LogWarning("Failed to create role {Role}: {Errors}", role, string.Join(", ", result.Errors.Select(e => e.Description)));
                    else
                        logger.LogInformation("Created role {Role}", role);
                }
                else
                {
                    logger.LogDebug("Role {Role} already exists", role);
                }
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Transient DB error while ensuring role {Role} (attempt {Attempt}/{Max})", role, attempt, roleMaxAttempts);
                if (attempt == roleMaxAttempts) throw;
                await Task.Delay(roleDelay);
                roleDelay *= 2;
            }
        }
    }
}

// Probe helper (TCP-level)
static async Task<bool> ProbeDbTcpAsync(string connectionString, ILogger logger, TimeSpan timeout)
{
    try
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var host = builder.Host;
        var port = builder.Port;

        logger.LogInformation("Probing TCP connectivity to PostgreSQL at {Host}:{Port}", host, port);

        if (string.IsNullOrWhiteSpace(host))
        {
            logger.LogWarning("Probe skipped: connection string host is empty.");
            return false;
        }

        // Try direct connect first; then fall back to loopback and resolved addresses.
        // This helps when IPv6/IPv4 resolution differs from what PostgreSQL is bound to.
        var candidates = new List<string> { host };
        if (!string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)) candidates.Add("127.0.0.1");
        if (!string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)) candidates.Add("localhost");

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (await TryTcpConnectAsync(candidate, port, timeout, logger))
            {
                logger.LogInformation("TCP probe to {Host}:{Port} succeeded", candidate, port);
                return true;
            }
        }

        return false;
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "TCP probe to PostgreSQL failed");
        return false;
    }
}

static async Task<bool> TryTcpConnectAsync(string host, int port, TimeSpan timeout, ILogger logger)
{
    try
    {
        using var tcp = new TcpClient();
        var connectTask = tcp.ConnectAsync(host, port);
        var delayTask = Task.Delay(timeout);
        var completed = await Task.WhenAny(connectTask, delayTask);
        if (completed != connectTask)
        {
            logger.LogWarning("TCP probe to {Host}:{Port} timed out after {Timeout}s", host, port, timeout.TotalSeconds);
            return false;
        }

        await connectTask;
        return true;
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "TCP probe to {Host}:{Port} failed", host, port);
        return false;
    }
}

// Minimal API DTOs
namespace PublicTicketSystem
{
    public record EmailTicketIntakeRequest(string? Subject, string? From, string? Body, TicketPriority? Priority, int ProjectId = 0, string? CreatedByUserId = null);

    public record TicketDto(int Id, string Title, string? Description, TicketStatus Status, TicketPriority Priority, DateTimeOffset CreatedAt, int? ProjectId, string? AssignedToUserId)
    {
        public static TicketDto FromEntity(Ticket t) => new(t.Id, t.Title, t.Description, t.Status, t.Priority, t.CreatedAt, t.ProjectId, t.AssignedToUserId);
    }

    public record TicketDetailsDto(int Id, string Title, string? Description, TicketStatus Status, TicketPriority Priority, DateTimeOffset CreatedAt, int? ProjectId, string? AssignedToUserId, IEnumerable<object> Comments, IEnumerable<object> Attachments)
    {
        public static TicketDetailsDto FromEntity(Ticket t) => new(
            t.Id,
            t.Title,
            t.Description,
            t.Status,
            t.Priority,
            t.CreatedAt,
            t.ProjectId,
            t.AssignedToUserId,
            t.Comments.Select(c => new { c.Id, c.Content, c.UserId, c.CreatedAt }),
            t.Attachments.Select(a => new { a.Id, a.FileName, a.FilePath, a.UploadedByUserId, a.UploadedAt })
        );
    }

    public record TicketCreateDto(string Title, string? Description, TicketStatus Status, TicketPriority Priority, int ProjectId, string? AssignedToUserId, int? SprintId);

    public record TicketUpdateDto(string Title, string? Description, TicketStatus Status, TicketPriority Priority, int ProjectId, string? AssignedToUserId, int? SprintId);

    public record StatusChangeDto(string Status);

    public record CommentCreateDto(string Content);
}