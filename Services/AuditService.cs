using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Services
{
    public sealed class AuditService : IAuditService
    {
        private readonly ApplicationDbContext _db;

        public AuditService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task LogAsync(string entityName, int entityId, string action, string? userId, string? changes, CancellationToken cancellationToken = default)
        {
            var entry = new AuditLog
            {
                EntityName = entityName,
                EntityId = entityId,
                Action = action,
                UserId = userId,
                Changes = changes
            };

            _db.AuditLogs.Add(entry);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
