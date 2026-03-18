using System.Collections.Generic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PublicTicketSystem.Pages.Reports
{
    [AllowAnonymous]
    public class IndexModel : PageModel
    {
        public record ReportCard(string Title, string Slug);

        public List<ReportCard> DefaultCards { get; } = new()
        {
            new("Workload", "workload"),
            new("Satisfaction", "satisfaction"),
            new("Requests deflected", "requests-deflected"),
            new("Requests resolved", "requests-resolved")
        };

        public List<ReportCard> CustomCards { get; } = new()
        {
            new("Created vs Resolved", "created-vs-resolved"),
            new("Time to resolution", "time-to-resolution"),
            new("SLA met vs breached", "sla-met-vs-breached"),
            new("Incidents by priority", "incidents-by-priority"),
            new("SLA success rate", "sla-success-rate"),
            new("Service requests", "service-requests"),
            new("Mark-Leo Baroro", "mark-leo-baroro")
        };

        public void OnGet() { }
    }
}
