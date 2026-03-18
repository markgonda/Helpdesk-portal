using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PublicTicketSystem.Services.Sms;

/// <summary>
/// Minimal Twilio SMS sender (no external SDK). Configure via appsettings:
///   "Twilio": { "AccountSid": "...", "AuthToken": "...", "FromNumber": "+15551234567" }
/// </summary>
public sealed class TwilioSmsSender : ISmsSender
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TwilioOptions _options;
    private readonly ILogger<TwilioSmsSender> _logger;

    public TwilioSmsSender(IHttpClientFactory httpClientFactory, IOptions<TwilioOptions> options, ILogger<TwilioSmsSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(string toPhoneNumber, string message, CancellationToken ct = default)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException("Twilio is not configured. Please set Twilio:AccountSid, Twilio:AuthToken, and Twilio:FromNumber.");
        }

        var client = _httpClientFactory.CreateClient(nameof(TwilioSmsSender));

        var requestUrl = $"https://api.twilio.com/2010-04-01/Accounts/{_options.AccountSid}/Messages.json";
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl);

        // Basic auth: AccountSid:AuthToken
        var creds = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_options.AccountSid}:{_options.AuthToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", creds);

        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["To"] = toPhoneNumber,
            ["From"] = _options.FromNumber!,
            ["Body"] = message,
        });

        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("Twilio SMS send failed. Status={Status}. Body={Body}", response.StatusCode, body);
            response.EnsureSuccessStatusCode();
        }
    }
}
