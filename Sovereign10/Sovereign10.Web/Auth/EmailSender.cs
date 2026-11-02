using System.Net;
using System.Net.Mail;

namespace Sovereign10.Web.Auth;

public sealed class EmailSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "Sovereign 10";
    public string? PublicBaseUrl { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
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
            From = new MailAddress(_settings.FromAddress ?? _settings.Username!, _settings.FromName),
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
