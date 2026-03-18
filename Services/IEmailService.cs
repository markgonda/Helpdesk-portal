using System.Threading;
using System.Threading.Tasks;

namespace PublicTicketSystem.Services
{
    public interface IEmailService
    {
        Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
    }
}
