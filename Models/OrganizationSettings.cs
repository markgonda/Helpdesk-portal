using System.ComponentModel.DataAnnotations;

namespace PublicTicketSystem.Models;

public class OrganizationSettings
{
    public int Id { get; set; } = 1;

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

    [StringLength(256), EmailAddress]
    public string? SupportEmail { get; set; }

    [StringLength(32)]
    public string? ThemeColor { get; set; } = "#2563eb";

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
