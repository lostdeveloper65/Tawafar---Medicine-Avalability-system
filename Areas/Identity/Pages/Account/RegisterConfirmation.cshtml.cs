using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Tawafar_v1.Models;
using Tawafar_v1.Services;

namespace Tawafar_v1.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterConfirmationModel(
    UserManager<ApplicationUser> userManager,
    IOptions<EmailSettings> emailSettings) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly EmailSettings _emailSettings = emailSettings.Value;

    public string Email { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }

    public bool IsAlreadyConfirmed { get; set; }

    public bool IsSmtpConfigured { get; set; }

    public bool DisplayConfirmAccountLink { get; set; }

    public string? EmailConfirmationUrl { get; set; }

    public async Task<IActionResult> OnGetAsync(string? email, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return LocalRedirect(Url.Content("~/"));
        }

        Email = email.Trim();
        ReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : Url.Content("~/");

        var user = await _userManager.FindByEmailAsync(Email);
        if (user is null)
        {
            return NotFound($"Unable to load user with email '{Email}'.");
        }

        IsAlreadyConfirmed = await _userManager.IsEmailConfirmedAsync(user);
        IsSmtpConfigured = _emailSettings.IsSmtpConfigured;
        DisplayConfirmAccountLink = !IsAlreadyConfirmed && !IsSmtpConfigured;

        if (DisplayConfirmAccountLink)
        {
            EmailConfirmationUrl = await ConfirmationEmailHelper.BuildConfirmationUrlAsync(
                _userManager,
                Url,
                user,
                Request.Scheme,
                ReturnUrl);
        }

        return Page();
    }
}
