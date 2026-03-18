using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Pages.Search
{
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly ApplicationDbContext _db;

        public IndexModel(ApplicationDbContext db)
        {
            _db = db;
        }

        [BindProperty(SupportsGet = true)]
        public string? Q { get; set; }

        public string Query => (Q ?? string.Empty).Trim();

        public List<Ticket> Tickets { get; private set; } = new();
        public List<KnowledgeArticle> Articles { get; private set; } = new();

        public async Task OnGetAsync()
        {
            Tickets = new();
            Articles = new();

            if (string.IsNullOrWhiteSpace(Query)) return;

            var q = Query;
            var qLower = q.ToLowerInvariant();

            int? idQuery = null;
            if (int.TryParse(q, out var parsedId)) idQuery = parsedId;

            // Tickets
            var ticketsQ = _db.Tickets.AsNoTracking();
            if (idQuery.HasValue)
            {
                ticketsQ = ticketsQ.Where(t => t.Id == idQuery.Value
                                               || t.Title.ToLower().Contains(qLower)
                                               || (t.Description != null && t.Description.ToLower().Contains(qLower)));
            }
            else
            {
                ticketsQ = ticketsQ.Where(t => t.Title.ToLower().Contains(qLower)
                                               || (t.Description != null && t.Description.ToLower().Contains(qLower)));
            }

            Tickets = (await ticketsQ
                .Take(25)
                .ToListAsync())
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(25)
                .ToList();

            // Articles
            var articlesQ = _db.KnowledgeArticles.AsNoTracking();
            if (idQuery.HasValue)
            {
                var articleLower = q.ToLower();
                articlesQ = articlesQ.Where(a => a.Id == idQuery.Value
                                                 || a.Title.ToLower().Contains(articleLower)
                                                 || (a.Category != null && a.Category.ToLower().Contains(articleLower)));
            }
            else
            {
                var articleLower = q.ToLower();
                articlesQ = articlesQ.Where(a => a.Title.ToLower().Contains(articleLower)
                                                 || (a.Category != null && a.Category.ToLower().Contains(articleLower)));
            }

            Articles = (await articlesQ
                .Take(25)
                .ToListAsync())
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .Take(25)
                .ToList();

            // Truncate descriptions for nicer UI
            foreach (var t in Tickets)
            {
                if (!string.IsNullOrWhiteSpace(t.Description) && t.Description!.Length > 160)
                {
                    t.Description = t.Description.Substring(0, 160) + "…";
                }
            }
        }
    }
}
