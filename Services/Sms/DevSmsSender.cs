using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace PublicTicketSystem.Services.Sms;

/// <summary>
/// Development fallback sender that only logs the SMS content.
/// (Used when no real SMS provider is configured.)
/// </summary>
public sealed class DevSmsSender : ISmsSender
{
    private readonly ILogger<DevSmsSender> _logger;

    public DevSmsSender(ILogger<DevSmsSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toPhoneNumber, string message, CancellationToken ct = default)
    {
        _logger.LogWarning("DEV SMS to {To}: {Message}", toPhoneNumber, message);
        return Task.CompletedTask;
    }
}
