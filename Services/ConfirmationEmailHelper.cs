using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Shared helper for generating email confirmation links and branded confirmation email content.
/// </summary>
public static class ConfirmationEmailHelper
{
    public const string ConfirmationSubject = "Confirm your Tawafar email address";

    public static async Task<string> BuildConfirmationUrlAsync(
        UserManager<ApplicationUser> userManager,
        IUrlHelper urlHelper,
        ApplicationUser user,
        string scheme,
        string? returnUrl)
    {
        var userId = await userManager.GetUserIdAsync(user);
        var code = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

        var safeReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && urlHelper.IsLocalUrl(returnUrl)
            ? returnUrl
            : null;

        return urlHelper.Page(
                   "/Account/ConfirmEmail",
                   pageHandler: null,
                   values: new { area = "Identity", userId, code = encodedCode, returnUrl = safeReturnUrl },
                   protocol: scheme)
               ?? throw new InvalidOperationException("Could not generate the email confirmation URL.");
    }

    public static string BuildConfirmationEmailBody(
        string? recipientName,
        string callbackUrl,
        bool isResend = false)
    {
        var displayName = string.IsNullOrWhiteSpace(recipientName) ? "there" : recipientName.Trim();
        var encodedName = WebUtility.HtmlEncode(displayName);
        var encodedUrl = HtmlEncoder.Default.Encode(callbackUrl);

        var introCopy = isResend
            ? "You requested a new confirmation link for your Tawafar account. Please confirm your email address below to activate sign-in."
            : "Thank you for creating a Tawafar account. Please confirm your email address below to activate your account and sign in.";

        return $"""
            <p style="margin:0 0 14px;font-size:16px;font-weight:600;color:#0f766e;">
                Hello {encodedName},
            </p>
            <p style="margin:0 0 18px;color:#334155;">
                {introCopy}
            </p>
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:24px 0;">
                <tr>
                    <td align="center" bgcolor="#0d9488" style="border-radius:999px;">
                        <a href="{encodedUrl}"
                           target="_blank"
                           style="display:inline-block;padding:13px 28px;font-family:'Segoe UI',Roboto,'Helvetica Neue',Arial,sans-serif;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:999px;background-color:#0d9488;">
                            Confirm Email Address
                        </a>
                    </td>
                </tr>
            </table>
            <p style="margin:0 0 8px;font-size:13px;color:#64748b;">
                If the button above does not work, copy and paste this link into your browser:
            </p>
            <p style="margin:0 0 16px;font-size:12px;line-height:1.5;word-break:break-all;background-color:#f0fdfa;border:1px solid #ccfbf1;border-radius:8px;padding:10px 12px;">
                <a href="{encodedUrl}" style="color:#0f766e;text-decoration:underline;">{encodedUrl}</a>
            </p>
            <p style="margin:0;font-size:13px;color:#64748b;">
                Once confirmed, you can sign in to search nearby pharmacy inventory, submit availability reports, or manage your pharmacy dashboard.
            </p>
            """;
    }
}
