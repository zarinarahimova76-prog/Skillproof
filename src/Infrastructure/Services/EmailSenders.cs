using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;

namespace SkillProof.Infrastructure.Services;

/// <summary>Отправка писем через SMTP (используется, когда задан Smtp:Host).</summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _o = options.Value;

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
/// Режим разработки без SMTP: письмо пишется в журнал (тело — на уровне Debug).
/// Включается автоматически, если Smtp:Host не задан.
/// </summary>
internal sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        logger.LogInformation("Email (SMTP is not configured) to {Recipient}: {Subject}", to, subject);
        // SMTP не настроен (режим разработки): тело письма с токеном пишем в лог, чтобы ссылку можно было взять из логов.
        logger.LogInformation("Email body for {Recipient}: {Body}", to, htmlBody);
        return Task.CompletedTask;
    }
}
