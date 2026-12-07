using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.Services;

namespace Tawafar_v1.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ResendEmailConfirmationModel(
    UserManager<ApplicationUser> userManager,
    IEmailSender emailSender,
    IOptions<EmailSettings> emailSettings,
    ILogger<ResendEmailConfirmationModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly IEmailSender _emailSender = emailSender;
    private readonly EmailSettings _emailSettings = emailSettings.Value;
    private readonly ILogger<ResendEmailConfirmationModel> _logger = logger;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool EmailSent { get; set; }

    public bool IsSmtpConfigured { get; set; }

    public bool DisplayConfirmAccountLink { get; set; }

    public string? EmailConfirmationUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;
    }

    public void OnGet(string? email = null)
    {
        if (!string.IsNullOrWhiteSpace(email))
        {
            Input.Email = email.Trim();
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Input.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);
        IsSmtpConfigured = _emailSettings.IsSmtpConfigured;

        if (user is not null && !await _userManager.IsEmailConfirmedAsync(user))
        {
            var defaultReturnUrl = await _userManager.IsInRoleAsync(user, DbSeeder.Roles.PharmacyOwner)
                ? Url.Content("~/Pharmacy")
                : Url.Content("~/");

            var callbackUrl = await ConfirmationEmailHelper.BuildConfirmationUrlAsync(
                _userManager,
                Url,
                user,
                Request.Scheme,
                defaultReturnUrl);

            var emailBody = ConfirmationEmailHelper.BuildConfirmationEmailBody(
                user.FullName,
                callbackUrl,
                isResend: true);

            await _emailSender.SendEmailAsync(email, ConfirmationEmailHelper.ConfirmationSubject, emailBody);
            _logger.LogInformation("Confirmation email re-sent to '{Email}'.", email);

            if (!IsSmtpConfigured)
            {
                DisplayConfirmAccountLink = true;
                EmailConfirmationUrl = callbackUrl;
            }
        }

        EmailSent = true;
        return Page();
    }
}
