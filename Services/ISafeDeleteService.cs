using System.Threading;
using System.Threading.Tasks;

namespace PublicTicketSystem.Services
{
    public record DeleteResult(bool Success, bool NotFound, bool Aborted, string Message)
    {
        public static DeleteResult Ok(string message = "Deleted.") => new(true, false, false, message);
        public static DeleteResult NotFoundResult(string message = "Not found.") => new(false, true, false, message);
        public static DeleteResult AbortedResult(string message) => new(false, false, true, message);
        public static DeleteResult Failed(string message) => new(false, false, false, message);
    }

    public interface ISafeDeleteService
    {
        Task<DeleteResult> SafeDeleteTicketAsync(int id, string? userId, object? requestContext = null, CancellationToken cancellationToken = default);
        Task<DeleteResult> SafeDeleteArticleAsync(int id, string? userId, object? requestContext = null, CancellationToken cancellationToken = default);
    }
}
