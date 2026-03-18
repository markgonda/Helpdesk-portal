using PublicTicketSystem.Models;

namespace PublicTicketSystem.Services;

public class TenantContext
{
    public OrganizationSettings Current { get; private set; } = new();

    public void SetCurrent(OrganizationSettings organization)
    {
        Current = organization ?? new OrganizationSettings();
    }
}
