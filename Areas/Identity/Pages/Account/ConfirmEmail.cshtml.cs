using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Tawafar_v1.Models;

namespace Tawafar_v1.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ConfirmEmailModel(
    UserManager<ApplicationUser> userManager,
    ILogger<ConfirmEmailModel> logger) : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly ILogger<ConfirmEmailModel> _logger = logger;

    public bool Succeeded { get; set; }

    public string StatusMessage { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }

    public async Task<IActionResult> OnGetAsync(string? userId, string? code, string? returnUrl = null)
    {
        ReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : Url.Content("~/");

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            Succeeded = false;
            StatusMessage = "This email confirmation link is incomplete or invalid. Please request a new confirmation email.";
            return Page();
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound($"Unable to load user with ID '{userId}'.");
        }

        string decodedCode;
        try
        {
            decodedCode = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            Succeeded = false;
            StatusMessage = "This confirmation link appears malformed or truncated. Please request a new confirmation email.";
            return Page();
        }

        var result = await _userManager.ConfirmEmailAsync(user, decodedCode);
        if (result.Succeeded)
        {
            Succeeded = true;
            StatusMessage = "Thank you for confirming your email address. Your Tawafar account is now verified and ready for sign-in.";
            _logger.LogInformation("User '{Email}' confirmed their email address.", user.Email);
            return Page();
        }

        if (await _userManager.IsEmailConfirmedAsync(user))
        {
            Succeeded = true;
            StatusMessage = "Your email address is already confirmed. You can sign in to your Tawafar account.";
            return Page();
        }

        Succeeded = false;
        StatusMessage = "We could not confirm your email address. The confirmation link may have expired or already been used.";
        _logger.LogWarning(
            "Email confirmation failed for user '{UserId}': {Errors}",
            userId,
            string.Join("; ", result.Errors.Select(e => e.Description)));

        return Page();
    }
}
