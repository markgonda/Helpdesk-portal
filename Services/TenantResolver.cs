using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Services;

public class TenantResolver
{
    private readonly ApplicationDbContext _db;

    public TenantResolver(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<OrganizationSettings> ResolveAsync(HttpContext httpContext)
    {
        var all = await _db.OrganizationSettings.AsNoTracking().OrderBy(x => x.OrganizationName).ToListAsync();
        if (all.Count == 0)
            return new OrganizationSettings { IsDefault = true, TenantKey = "default", OrganizationName = "Helpdesk Portal" };

        var requestedTenant = (httpContext.Request.Query["tenant"].FirstOrDefault() ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(requestedTenant))
        {
            var byQuery = all.FirstOrDefault(x => string.Equals(x.TenantKey, requestedTenant, StringComparison.OrdinalIgnoreCase));
            if (byQuery is not null)
                return byQuery;
        }

        var host = (httpContext.Request.Host.Host ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(host))
        {
            var byHost = all.FirstOrDefault(x => MatchesHost(x, host));
            if (byHost is not null)
                return byHost;
        }

        return all.FirstOrDefault(x => x.IsDefault) ?? all.First();
    }

    private static bool MatchesHost(OrganizationSettings organization, string host)
    {
        if (string.IsNullOrWhiteSpace(organization.Hostnames))
            return false;

        var candidates = organization.Hostnames
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return candidates.Any(candidate => string.Equals(candidate, host, StringComparison.OrdinalIgnoreCase));
    }
}
