using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PublicTicketSystem.Pages.Reports
{
    [AllowAnonymous]
    public class ViewModel : PageModel
    {
        // Known report titles (fallback to a prettified slug)
        private static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase)
        {
            ["workload"] = "Workload",
            ["satisfaction"] = "Satisfaction",
            ["requests-deflected"] = "Requests deflected",
            ["requests-resolved"] = "Requests resolved",
            ["created-vs-resolved"] = "Created vs Resolved",
            ["time-to-resolution"] = "Time to resolution",
            ["sla-met-vs-breached"] = "SLA met vs breached",
            ["incidents-by-priority"] = "Incidents by priority",
            ["sla-success-rate"] = "SLA success rate",
            ["service-requests"] = "Service requests",
            ["mark-leo-baroro"] = "Mark-Leo Baroro",
        };

        [BindProperty(SupportsGet = true)]
        public string Slug { get; set; } = "";

        public string Title { get; private set; } = "Report";

        public IActionResult OnGet()
        {
            if (string.IsNullOrWhiteSpace(Slug))
            {
                // If someone hits /Reports/View with no slug, just go back to Reports
                return RedirectToPage("/Reports/Index");
            }

            Title = Titles.TryGetValue(Slug, out var t) ? t : Prettify(Slug);
            return Page();
        }

        private static string Prettify(string slug)
        {
            slug = slug.Replace('-', ' ').Trim();
            return string.IsNullOrWhiteSpace(slug) ? "Report" : char.ToUpperInvariant(slug[0]) + slug[1..];
        }
    }
}
