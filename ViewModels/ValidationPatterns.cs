namespace Tawafar_v1.ViewModels;

/// <summary>
/// Shared validation patterns and error messages for user and pharmacy forms.
/// </summary>
public static class ValidationPatterns
{
    public const string PhoneRegex =
        @"^\s*(?:(?:\+|00)20[\s-]?0?(?:1[0125](?:[\s-]?\d){8}|(?:[2-9]|1[346-9])(?:[\s-]?\d){7,8})|01[0125](?:[\s-]?\d){8}|0(?:[2-9]|1[346-9])(?:[\s-]?\d){7,8}|(?:\+|00)(?!20)[1-9](?:[\s-]?\d){7,14}|[2-9](?:[\s-]?\d){9,13})\s*$";

    public const string PhoneErrorMessage =
        "Enter a valid Egyptian (e.g., 01012345678, +201012345678, 0222741100) or standard phone number.";
}
