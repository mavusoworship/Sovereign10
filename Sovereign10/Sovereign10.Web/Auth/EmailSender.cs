using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;

namespace Sovereign10.Web.Auth;

public sealed class EmailSettings
{
    public string Provider { get; set; } = "Smtp";
    public string? BrevoApiKey { get; set; }
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "Sovereign 10";
    public string? PublicBaseUrl { get; set; }

    public bool UsesBrevo => string.Equals(Provider, "Brevo", StringComparison.OrdinalIgnoreCase);

    public bool IsConfigured => UsesBrevo
        ? !string.IsNullOrWhiteSpace(BrevoApiKey) && !string.IsNullOrWhiteSpace(SenderAddress)
        : !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);

    public string? SenderAddress => string.IsNullOrWhiteSpace(FromAddress) ? Username : FromAddress;
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default);
}

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(EmailSettings settings, IHostEnvironment environment, ILogger<SmtpEmailSender> logger)
    {
        _settings = settings;
        _environment = environment;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default)
    {
        if (!_settings.IsConfigured)
        {
            if (_environment.IsDevelopment())
                _logger.LogWarning("Email is not configured. This email would have gone to {To}:\n{Body}", to, textBody);
            else
                _logger.LogError("Email is not configured, so an email to a player could not be sent.");
            return;
        }

        using var message = new MailMessage
        {
            From = new MailAddress(_settings.SenderAddress!, _settings.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(to);
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(textBody, null, "text/plain"));

        using var client = new SmtpClient(_settings.Host, _settings.Port)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_settings.Username, _settings.Password!.Replace(" ", string.Empty)),
            Timeout = 15000
        };

        await client.SendMailAsync(message, ct);
    }
}

public sealed class BrevoEmailSender : IEmailSender
{
    public const string HttpClientName = "brevo";
    private const string Endpoint = "https://api.brevo.com/v3/smtp/email";

    private readonly EmailSettings _settings;
    private readonly IHttpClientFactory _http;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(EmailSettings settings, IHttpClientFactory http, IHostEnvironment environment,
        ILogger<BrevoEmailSender> logger)
    {
        _settings = settings;
        _http = http;
        _environment = environment;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default)
    {
        if (!_settings.IsConfigured)
        {
            if (_environment.IsDevelopment())
                _logger.LogWarning("Email is not configured. This email would have gone to {To}:\n{Body}", to, textBody);
            else
                _logger.LogError("Email is not configured, so an email to a player could not be sent.");
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Add("api-key", _settings.BrevoApiKey);
        request.Headers.Add("accept", "application/json");
        request.Content = JsonContent.Create(new
        {
            sender = new { name = _settings.FromName, email = _settings.SenderAddress },
            to = new[] { new { email = to } },
            subject,
            htmlContent = htmlBody,
            textContent = textBody
        });

        using var response = await _http.CreateClient(HttpClientName).SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            _logger.LogError("Brevo refused an email (HTTP {Status}).", (int)response.StatusCode);
    }
}
