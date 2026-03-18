using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;
using System.ComponentModel.DataAnnotations;

namespace PublicTicketSystem.Pages.Admin.Branding;

[Authorize(Roles = "Admin")]
public class IndexModel : PageModel
{
    private readonly ApplicationDbContext _db;

    public IndexModel(ApplicationDbContext db)
    {
        _db = db;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public List<OrganizationSettings> Organizations { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? Tenant { get; set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public class InputModel
    {
        [Required, StringLength(80)]
        public string TenantKey { get; set; } = "default";

        [StringLength(400)]
        public string? Hostnames { get; set; }

        public bool IsDefault { get; set; } = false;

        [Required, StringLength(160)]
        public string OrganizationName { get; set; } = "Helpdesk Portal";

        [StringLength(160)]
        public string? HeaderTitle { get; set; } = "Helpdesk Portal";

        [StringLength(160)]
        public string? LoginTitle { get; set; } = "Welcome back";

        [StringLength(400)]
        public string? LoginSubtitle { get; set; } = "Sign in to manage tickets, knowledge, and team activity from one workspace.";

        [StringLength(512)]
        public string? LogoPath { get; set; }

        [EmailAddress, StringLength(256)]
        public string? SupportEmail { get; set; }

        [StringLength(32)]
        public string? ThemeColor { get; set; } = "#2563eb";
    }

    public async Task OnGetAsync()
    {
        Organizations = await _db.OrganizationSettings.AsNoTracking().OrderBy(x => x.OrganizationName).ToListAsync();
        var settings = !string.IsNullOrWhiteSpace(Tenant)
            ? Organizations.FirstOrDefault(x => string.Equals(x.TenantKey, Tenant, StringComparison.OrdinalIgnoreCase))
            : Organizations.FirstOrDefault(x => x.IsDefault) ?? Organizations.FirstOrDefault();

        if (settings is null)
        {
            Input = new InputModel();
            return;
        }

        Tenant = settings.TenantKey;
        Input = new InputModel
        {
            TenantKey = settings.TenantKey,
            Hostnames = settings.Hostnames,
            IsDefault = settings.IsDefault,
            OrganizationName = settings.OrganizationName,
            HeaderTitle = settings.HeaderTitle,
            LoginTitle = settings.LoginTitle,
            LoginSubtitle = settings.LoginSubtitle,
            LogoPath = settings.LogoPath,
            SupportEmail = settings.SupportEmail,
            ThemeColor = settings.ThemeColor
        };
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        Organizations = await _db.OrganizationSettings.OrderBy(x => x.OrganizationName).ToListAsync();
        var tenantKey = string.IsNullOrWhiteSpace(Input.TenantKey) ? "default" : Input.TenantKey.Trim().ToLowerInvariant();
        var settings = await _db.OrganizationSettings.FirstOrDefaultAsync(x => x.TenantKey == tenantKey);
        if (settings is null)
        {
            settings = new OrganizationSettings();
            _db.OrganizationSettings.Add(settings);
        }

        settings.TenantKey = tenantKey;
        settings.Hostnames = string.IsNullOrWhiteSpace(Input.Hostnames) ? null : Input.Hostnames.Trim();
        settings.IsDefault = Input.IsDefault;
        settings.OrganizationName = Input.OrganizationName.Trim();
        settings.HeaderTitle = string.IsNullOrWhiteSpace(Input.HeaderTitle) ? Input.OrganizationName.Trim() : Input.HeaderTitle.Trim();
        settings.LoginTitle = string.IsNullOrWhiteSpace(Input.LoginTitle) ? "Welcome back" : Input.LoginTitle.Trim();
        settings.LoginSubtitle = string.IsNullOrWhiteSpace(Input.LoginSubtitle) ? null : Input.LoginSubtitle.Trim();
        settings.LogoPath = string.IsNullOrWhiteSpace(Input.LogoPath) ? null : Input.LogoPath.Trim();
        settings.SupportEmail = string.IsNullOrWhiteSpace(Input.SupportEmail) ? null : Input.SupportEmail.Trim();
        settings.ThemeColor = string.IsNullOrWhiteSpace(Input.ThemeColor) ? "#2563eb" : Input.ThemeColor.Trim();
        settings.UpdatedAt = DateTimeOffset.UtcNow;

        if (settings.IsDefault)
        {
            var others = await _db.OrganizationSettings.Where(x => x.Id != settings.Id).ToListAsync();
            foreach (var other in others)
            {
                other.IsDefault = false;
            }
        }

        await _db.SaveChangesAsync();
        StatusMessage = "Organization settings updated.";
        return RedirectToPage(new { tenant = settings.TenantKey });
    }
}
