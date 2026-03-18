using System.Threading;
using System.Threading.Tasks;

namespace PublicTicketSystem.Services.Sms;

public interface ISmsSender
{
    Task SendAsync(string toPhoneNumber, string message, CancellationToken ct = default);
}
