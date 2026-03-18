using System.Threading;
using System.Threading.Tasks;

namespace PublicTicketSystem.Services
{
    public interface IAuditService
    {
        Task LogAsync(string entityName, int entityId, string action, string? userId, string? changes, CancellationToken cancellationToken = default);
    }
}
