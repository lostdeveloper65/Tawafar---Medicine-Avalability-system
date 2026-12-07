namespace Tawafar_v1.Services;

/// <summary>
/// Represents a single deduplicated drug candidate retrieved from OpenFDA.
/// </summary>
public sealed record ExternalDrugMatch(
    string BrandName,
    string GenericName,
    string Strength,
    string DosageForm,
    string CategoryHint,
    string? SuggestedCategory = null,
    string? PackageSizeHint = null,
    string? SuggestedRegulatoryClass = null,
    string? DeaSchedule = null);

/// <summary>
/// Represents the outcome of an OpenFDA external drug lookup query.
/// </summary>
public sealed record ExternalDrugLookupResult(
    bool Succeeded,
    string? Message,
    IReadOnlyList<ExternalDrugMatch> Matches);

/// <summary>
/// Queries the OpenFDA drug NDC directory to assist medicine metadata entry.
/// </summary>
public interface IExternalDrugLookupService
{
    Task<ExternalDrugLookupResult> SearchAsync(
        string? query,
        CancellationToken cancellationToken = default);
}
