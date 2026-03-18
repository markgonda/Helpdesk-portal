using System.Threading;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MimeKit;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using PublicTicketSystem.Services.Email;

namespace PublicTicketSystem.Services.Email
{
    public class SmtpEmailService : PublicTicketSystem.Services.IEmailService
    {
        private readonly SmtpOptions _options;
        private readonly ILogger<SmtpEmailService> _logger;

        public SmtpEmailService(IOptions<SmtpOptions> options, ILogger<SmtpEmailService> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_options.FromName ?? string.Empty, _options.From ?? string.Empty));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;

            var builder = new BodyBuilder { HtmlBody = body };
            message.Body = builder.ToMessageBody();

            try
            {
                using var client = new SmtpClient();
                await client.ConnectAsync(_options.Host, _options.Port, MailKit.Security.SecureSocketOptions.StartTls, cancellationToken);
                if (!string.IsNullOrEmpty(_options.User))
                {
                    await client.AuthenticateAsync(_options.User, _options.Pass, cancellationToken);
                }

                await client.SendAsync(message, cancellationToken);
                await client.DisconnectAsync(true, cancellationToken);

                _logger.LogInformation("Email sent to {To} (Subject={Subject}) via SMTP {Host}:{Port}", to, subject, _options.Host, _options.Port);
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {To} via SMTP", to);
                throw;
            }
        }
    }
}
