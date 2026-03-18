using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace PublicTicketSystem.Services
{
    public sealed class NoOpEmailService : IEmailService
    {
        private readonly ILogger<NoOpEmailService> _logger;

        public NoOpEmailService(ILogger<NoOpEmailService> logger)
        {
            _logger = logger;
        }

        public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Email suppressed (NoOpEmailService). To={To}, Subject={Subject}", to, subject);
            return Task.CompletedTask;
        }
    }
}
