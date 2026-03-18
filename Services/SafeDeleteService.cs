using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PublicTicketSystem.Data;

namespace PublicTicketSystem.Services
{
    public class SafeDeleteService : ISafeDeleteService
    {
        private readonly ApplicationDbContext _db;
        private readonly IAuditService _audit;
        private readonly ILogger<SafeDeleteService> _logger;

        private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web)
        {
            WriteIndented = false
        };

        public SafeDeleteService(ApplicationDbContext db, IAuditService audit, ILogger<SafeDeleteService> logger)
        {
            _db = db;
            _audit = audit;
            _logger = logger;
        }

        public async Task<DeleteResult> SafeDeleteTicketAsync(int id, string? userId, object? requestContext = null, CancellationToken cancellationToken = default)
        {
            if (id <= 0)
                return DeleteResult.Failed("Invalid ticket id.");

            var ticket = await _db.Tickets.AsTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
            if (ticket == null)
                return DeleteResult.NotFoundResult("Ticket not found.");

            // Snapshot for audit BEFORE delete
            var ticketSnapshot = ticket;

            var ticketsBefore = await _db.Tickets.CountAsync(cancellationToken);
            var articlesBefore = await _db.KnowledgeArticles.CountAsync(cancellationToken);

            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                // Some tables (e.g., views/stars) may have FK constraints to Tickets but are not
                // configured via navigation properties. Remove them explicitly to avoid FK violations.
                var views = await _db.TicketViews.Where(v => v.TicketId == id).ToListAsync(cancellationToken);
                if (views.Count > 0) _db.TicketViews.RemoveRange(views);

                var stars = await _db.TicketStars.Where(s => s.TicketId == id).ToListAsync(cancellationToken);
                if (stars.Count > 0) _db.TicketStars.RemoveRange(stars);

                // Comments/attachments are configured Cascade, but removing explicitly is fine and helps
                // if the DB schema was created with different delete rules.
                var comments = await _db.TicketComments.Where(c => c.TicketId == id).ToListAsync(cancellationToken);
                if (comments.Count > 0) _db.TicketComments.RemoveRange(comments);

                var attachments = await _db.TicketAttachments.Where(a => a.TicketId == id).ToListAsync(cancellationToken);
                if (attachments.Count > 0) _db.TicketAttachments.RemoveRange(attachments);

                _db.Tickets.Remove(ticket);
                await _db.SaveChangesAsync(cancellationToken);

                var ticketsAfter = await _db.Tickets.CountAsync(cancellationToken);
                var articlesAfter = await _db.KnowledgeArticles.CountAsync(cancellationToken);

                // Guard against unexpected side effects
                if (ticketsBefore - ticketsAfter != 1 || articlesBefore != articlesAfter)
                {
                    await tx.RollbackAsync(cancellationToken);
                    _logger.LogWarning("SafeDeleteTicket aborted: unexpected row changes. ticketsBefore={TicketsBefore}, ticketsAfter={TicketsAfter}, articlesBefore={ArticlesBefore}, articlesAfter={ArticlesAfter}",
                        ticketsBefore, ticketsAfter, articlesBefore, articlesAfter);
                    return DeleteResult.AbortedResult("Delete aborted: unexpected rows affected.");
                }

                await tx.CommitAsync(cancellationToken);

                // Audit (best-effort)
                try
                {
                    var payload = new { Entity = ticketSnapshot, Request = requestContext };
                    var changesJson = JsonSerializer.Serialize(payload, s_jsonOptions);
                    await _audit.LogAsync("Ticket", id, "Deleted", userId, changesJson, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "SafeDeleteTicket audit failed for ticket {TicketId}", id);
                }

                return DeleteResult.Ok("Ticket deleted.");
            }
            catch (Exception ex)
            {
                try { await tx.RollbackAsync(cancellationToken); } catch { }
                _logger.LogError(ex, "SafeDeleteTicket failed for ticket {TicketId}", id);
                return DeleteResult.Failed("Delete failed.");
            }
        }

        public async Task<DeleteResult> SafeDeleteArticleAsync(int id, string? userId, object? requestContext = null, CancellationToken cancellationToken = default)
        {
            if (id <= 0)
                return DeleteResult.Failed("Invalid article id.");

            var article = await _db.KnowledgeArticles.AsTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
            if (article == null)
                return DeleteResult.NotFoundResult("Article not found.");

            var articleSnapshot = article;

            var ticketsBefore = await _db.Tickets.CountAsync(cancellationToken);
            var articlesBefore = await _db.KnowledgeArticles.CountAsync(cancellationToken);

            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                _db.KnowledgeArticles.Remove(article);
                await _db.SaveChangesAsync(cancellationToken);

                var ticketsAfter = await _db.Tickets.CountAsync(cancellationToken);
                var articlesAfter = await _db.KnowledgeArticles.CountAsync(cancellationToken);

                if (articlesBefore - articlesAfter != 1 || ticketsBefore != ticketsAfter)
                {
                    await tx.RollbackAsync(cancellationToken);
                    _logger.LogWarning("SafeDeleteArticle aborted: unexpected row changes. ticketsBefore={TicketsBefore}, ticketsAfter={TicketsAfter}, articlesBefore={ArticlesBefore}, articlesAfter={ArticlesAfter}",
                        ticketsBefore, ticketsAfter, articlesBefore, articlesAfter);
                    return DeleteResult.AbortedResult("Delete aborted: unexpected rows affected.");
                }

                await tx.CommitAsync(cancellationToken);

                try
                {
                    var payload = new { Entity = articleSnapshot, Request = requestContext };
                    var changesJson = JsonSerializer.Serialize(payload, s_jsonOptions);
                    await _audit.LogAsync("KnowledgeArticle", id, "Deleted", userId, changesJson, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "SafeDeleteArticle audit failed for article {ArticleId}", id);
                }

                return DeleteResult.Ok("Article deleted.");
            }
            catch (Exception ex)
            {
                try { await tx.RollbackAsync(cancellationToken); } catch { }
                _logger.LogError(ex, "SafeDeleteArticle failed for article {ArticleId}", id);
                return DeleteResult.Failed("Delete failed.");
            }
        }
    }
}
