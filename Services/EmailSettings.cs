namespace Tawafar_v1.Services;

/// <summary>
/// Configuration settings for SMTP email delivery and account confirmation behavior.
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "EmailSettings";

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromEmail { get; set; } = string.Empty;

    public string FromName { get; set; } = "Tawafar";

    public bool RequireConfirmedAccount { get; set; } = true;

    /// <summary>
    /// Returns true when required SMTP host and username values are configured.
    /// </summary>
    public bool IsSmtpConfigured =>
        !string.IsNullOrWhiteSpace(SmtpHost)
        && !string.IsNullOrWhiteSpace(Username);
}
