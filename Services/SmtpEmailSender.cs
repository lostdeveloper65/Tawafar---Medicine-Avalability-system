using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;

namespace Tawafar_v1.Services;

/// <summary>
/// Sends transactional HTML emails via SMTP, with a safe logging fallback when SMTP is not configured.
/// </summary>
public sealed partial class SmtpEmailSender(
    IOptions<EmailSettings> options,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly EmailSettings _settings = options.Value;
    private readonly ILogger<SmtpEmailSender> _logger = logger;

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        var safeHtmlBody = htmlMessage ?? string.Empty;

        if (!_settings.IsSmtpConfigured)
        {
            LogFallbackEmail(email.Trim(), subject.Trim(), safeHtmlBody);
            return;
        }

        var host = _settings.SmtpHost.Trim();
        var port = _settings.SmtpPort > 0 ? _settings.SmtpPort : 587;
        var username = _settings.Username.Trim();
        var fromEmail = !string.IsNullOrWhiteSpace(_settings.FromEmail)
            ? _settings.FromEmail.Trim()
            : username;
        var fromName = !string.IsNullOrWhiteSpace(_settings.FromName)
            ? _settings.FromName.Trim()
            : "Tawafar";

        var renderedHtml = WrapWithTawafarTemplate(subject.Trim(), safeHtmlBody);

        using var mailMessage = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName, Encoding.UTF8),
            Subject = subject.Trim(),
            SubjectEncoding = Encoding.UTF8,
            Body = renderedHtml,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true
        };
        mailMessage.To.Add(new MailAddress(email.Trim()));

        using var smtpClient = new SmtpClient(host, port)
        {
            EnableSsl = _settings.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, _settings.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };

        try
        {
            await smtpClient.SendMailAsync(mailMessage);
            _logger.LogInformation(
                "Sent email to '{Recipient}' via SMTP ({Host}:{Port}) with subject '{Subject}'.",
                email.Trim(),
                host,
                port,
                subject.Trim());
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send email to '{Recipient}' via SMTP ({Host}:{Port}) with subject '{Subject}'.",
                email.Trim(),
                host,
                port,
                subject.Trim());
            throw;
        }
    }

    private void LogFallbackEmail(string recipient, string subject, string htmlMessage)
    {
        var links = ExtractLinks(htmlMessage);
        if (links.Count > 0)
        {
            _logger.LogInformation(
                "SMTP is not configured (SmtpHost or Username is empty). Email fallback for '{Recipient}' | Subject: '{Subject}' | Action Link(s): {Links}",
                recipient,
                subject,
                string.Join(" | ", links));
            return;
        }

        _logger.LogInformation(
            "SMTP is not configured (SmtpHost or Username is empty). Email fallback for '{Recipient}' | Subject: '{Subject}' | Message: {Message}",
            recipient,
            subject,
            htmlMessage);
    }

    private static List<string> ExtractLinks(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }

        var links = new List<string>();
        foreach (Match match in HrefRegex().Matches(html))
        {
            var decoded = WebUtility.HtmlDecode(match.Groups["url"].Value).Trim();
            if (!string.IsNullOrWhiteSpace(decoded)
                && !decoded.StartsWith('#')
                && !links.Contains(decoded, StringComparer.Ordinal))
            {
                links.Add(decoded);
            }
        }

        return links;
    }

    private static string WrapWithTawafarTemplate(string subject, string htmlBody)
    {
        if (htmlBody.TrimStart().StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase))
        {
            return htmlBody;
        }

        var encodedSubject = WebUtility.HtmlEncode(subject);

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <title>{{encodedSubject}}</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f4f8f8;font-family:'Segoe UI',Roboto,'Helvetica Neue',Arial,sans-serif;color:#1e293b;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#f4f8f8;padding:32px 16px;">
                    <tr>
                        <td align="center">
                            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px;background-color:#ffffff;border:1px solid #e2eceb;border-radius:16px;overflow:hidden;box-shadow:0 6px 24px rgba(15,23,42,0.06);">
                                <tr>
                                    <td style="background:linear-gradient(135deg,#0f766e 0%,#0d9488 60%,#10b981 100%);background-color:#0d9488;padding:24px 32px;color:#ffffff;">
                                        <div style="font-size:22px;font-weight:700;letter-spacing:-0.01em;margin-bottom:4px;">
                                            Tawafar &bull; &#1578;&#1608;&#1575;&#1601;&#1585;
                                        </div>
                                        <div style="font-size:13px;opacity:0.92;">
                                            Smart Medicine Availability &amp; Reservation Network
                                        </div>
                                    </td>
                                </tr>
                                <tr>
                                    <td style="padding:32px;font-size:15px;line-height:1.65;color:#1e293b;">
                                        {{htmlBody}}
                                    </td>
                                </tr>
                                <tr>
                                    <td style="padding:20px 32px;background-color:#f8fbfb;border-top:1px solid #e2eceb;font-size:12px;line-height:1.5;color:#64748b;">
                                        <div style="margin-bottom:4px;font-weight:600;color:#0f766e;">
                                            &copy; 2026 Tawafar &mdash; Smart Medicine Availability &amp; Reservation Network
                                        </div>
                                        <div>
                                            If you did not request this email, you can safely ignore it.
                                        </div>
                                    </td>
                                </tr>
                            </table>
                        </td>
                    </tr>
                </table>
            </body>
            </html>
            """;
    }

    [GeneratedRegex("href\\s*=\\s*[\"'](?<url>[^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex HrefRegex();
}
