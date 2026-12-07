using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.Services;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserStore<ApplicationUser> _userStore;
    private readonly IUserEmailStore<ApplicationUser> _emailStore;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<RegisterModel> _logger;

    public RegisterModel(
        UserManager<ApplicationUser> userManager,
        IUserStore<ApplicationUser> userStore,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender,
        ILogger<RegisterModel> logger)
    {
        _userManager = userManager;
        _userStore = userStore;
        _emailStore = GetEmailStore();
        _signInManager = signInManager;
        _emailSender = emailSender;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "First name is required.")]
        [StringLength(70, MinimumLength = 2, ErrorMessage = "First name must be between 2 and 70 characters.")]
        [Display(Name = "First Name")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Last name is required.")]
        [StringLength(70, MinimumLength = 2, ErrorMessage = "Last name must be between 2 and 70 characters.")]
        [Display(Name = "Last Name")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Phone number is required.")]
        [StringLength(25, ErrorMessage = "Phone number cannot exceed 25 characters.")]
        [RegularExpression(ValidationPatterns.PhoneRegex, ErrorMessage = ValidationPatterns.PhoneErrorMessage)]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        [Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select an account type.")]
        [Display(Name = "Account Type")]
        public string AccountType { get; set; } = DbSeeder.Roles.User;
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;

        // Enforce strict allowlist: users may only register as Patient (User) or PharmacyOwner, never Admin.
        var selectedRole = Input.AccountType?.Trim() switch
        {
            DbSeeder.Roles.User => DbSeeder.Roles.User,
            DbSeeder.Roles.PharmacyOwner => DbSeeder.Roles.PharmacyOwner,
            _ => null
        };

        if (selectedRole is null)
        {
            ModelState.AddModelError("Input.AccountType", "Invalid account type selected. Please choose Patient / Customer or Pharmacy Owner.");
        }

        var firstName = Input.FirstName?.Trim() ?? string.Empty;
        var lastName = Input.LastName?.Trim() ?? string.Empty;

        if (!string.IsNullOrEmpty(firstName) && firstName.Length < 2)
        {
            ModelState.AddModelError("Input.FirstName", "First name must be at least 2 characters.");
        }

        if (!string.IsNullOrEmpty(lastName) && lastName.Length < 2)
        {
            ModelState.AddModelError("Input.LastName", "Last name must be at least 2 characters.");
        }

        if (!ModelState.IsValid || selectedRole is null)
        {
            return Page();
        }

        var fullName = $"{firstName} {lastName}";
        if (fullName.Length > 150)
        {
            fullName = fullName[..150];
        }

        var email = Input.Email.Trim();
        var phoneNumber = Input.PhoneNumber.Trim();

        var user = new ApplicationUser
        {
            FullName = fullName,
            PhoneNumber = phoneNumber,
            CredibilityWeight = 1.0
        };

        await _userStore.SetUserNameAsync(user, email, CancellationToken.None);
        await _emailStore.SetEmailAsync(user, email, CancellationToken.None);

        var createResult = await _userManager.CreateAsync(user, Input.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return Page();
        }

        var roleResult = await _userManager.AddToRoleAsync(user, selectedRole);
        if (!roleResult.Succeeded)
        {
            _logger.LogError(
                "Failed to assign role '{Role}' to user '{Email}': {Errors}",
                selectedRole,
                email,
                string.Join("; ", roleResult.Errors.Select(e => e.Description)));

            await _userManager.DeleteAsync(user);
            ModelState.AddModelError(string.Empty, "Could not assign your account role. Please try again.");
            return Page();
        }

        _logger.LogInformation("User '{Email}' created a new account with role '{Role}'.", email, selectedRole);

        var hasSpecificReturnUrl = !string.IsNullOrWhiteSpace(returnUrl)
            && Url.IsLocalUrl(returnUrl)
            && !string.Equals(returnUrl, "/", StringComparison.Ordinal);

        var postConfirmReturnUrl = hasSpecificReturnUrl
            ? returnUrl!
            : selectedRole == DbSeeder.Roles.PharmacyOwner
                ? Url.Content("~/Pharmacy")
                : Url.Content("~/");

        if (_userManager.Options.SignIn.RequireConfirmedAccount)
        {
            var callbackUrl = await ConfirmationEmailHelper.BuildConfirmationUrlAsync(
                _userManager,
                Url,
                user,
                Request.Scheme,
                postConfirmReturnUrl);

            var emailBody = ConfirmationEmailHelper.BuildConfirmationEmailBody(fullName, callbackUrl);
            await _emailSender.SendEmailAsync(email, ConfirmationEmailHelper.ConfirmationSubject, emailBody);

            return RedirectToPage("RegisterConfirmation", new { email, returnUrl = postConfirmReturnUrl });
        }

        await _signInManager.SignInAsync(user, isPersistent: false);

        if (selectedRole == DbSeeder.Roles.PharmacyOwner)
        {
            TempData["Success"] =
                $"Welcome to Tawafar, {fullName}! Complete your pharmacy profile below to submit for verification.";
            return LocalRedirect(Url.Content("~/Pharmacy"));
        }

        TempData["Success"] = $"Welcome to Tawafar, {fullName}! Your account is ready.";
        return LocalRedirect(postConfirmReturnUrl);
    }

    private IUserEmailStore<ApplicationUser> GetEmailStore()
    {
        if (!_userManager.SupportsUserEmail)
        {
            throw new NotSupportedException("The configured UserManager requires a user store with email support.");
        }

        return (IUserEmailStore<ApplicationUser>)_userStore;
    }
}
