using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;

namespace SkillProof.Infrastructure.Services;

/// <summary>Отправка писем через HTTPS API Brevo (для хостингов, где SMTP закрыт). Используется, когда заданы Brevo:ApiKey и Brevo:FromEmail.</summary>
internal sealed class BrevoEmailSender(HttpClient http, IOptions<BrevoOptions> options, ILogger<BrevoEmailSender> logger) : IEmailSender
{
    private readonly BrevoOptions _o = options.Value;

    public bool CanDeliver => true;

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email");
            request.Headers.Add("api-key", _o.ApiKey!.Trim());
            request.Content = JsonContent.Create(new
            {
                sender = new { name = _o.FromName, email = _o.FromEmail!.Trim() },
                to = new[] { new { email = to } },
                subject,
                htmlContent = htmlBody
            });
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) return;

            var error = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Brevo rejected an email: {Status} {Error}", (int)response.StatusCode, error[..Math.Min(error.Length, 500)]);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Сбой почты не должен ломать бизнес-операцию (регистрация и т.п.): письмо можно запросить повторно.
            logger.LogError(ex, "Failed to send email through Brevo");
        }
    }
}

/// <summary>Отправка писем через SMTP (используется, когда задан Smtp:Host).</summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _o = options.Value;

    public bool CanDeliver => true;

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        using var message = new MailMessage(_o.From, to, subject, htmlBody) { IsBodyHtml = true };
        using var client = new SmtpClient(_o.Host, _o.Port) { EnableSsl = _o.UseSsl };
        if (!string.IsNullOrEmpty(_o.User)) client.Credentials = new NetworkCredential(_o.User, _o.Password);
        try
        {
            await client.SendMailAsync(message, ct);
        }
        catch (Exception ex)
        {
            // Сбой почты не должен ломать бизнес-операцию (регистрация и т.п.): письмо можно запросить повторно.
            logger.LogError(ex, "Failed to send email to {Recipient}", to);
        }
    }
}

/// <summary>
/// Почта не настроена. В письмах есть одноразовые ссылки (в том числе для смены пароля), поэтому их текст
/// попадает в журнал только при явном Email:LogBodies=true — для локального запуска.
/// </summary>
internal sealed class LoggingEmailSender(IOptions<EmailOptions> options, ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public bool CanDeliver => options.Value.LogBodies;

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (options.Value.LogBodies)
            logger.LogInformation("Email to {Recipient}: {Subject}\n{Body}", to, subject, htmlBody);
        else
            logger.LogWarning("Email is not configured, message was not sent: {Subject}", subject);
        return Task.CompletedTask;
    }
}
