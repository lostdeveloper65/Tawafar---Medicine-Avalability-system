using Tawafar_v1.Models;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

public enum PharmacyScopeStatus
{
    Success = 0,
    NotFound = 1,
    Forbidden = 2,
    NoPharmacyOwned = 3
}

public sealed record PharmacyScopeResult<T>(
    PharmacyScopeStatus Status,
    T? Data = default,
    string? ErrorMessage = null);

/// <summary>
/// Provides pharmacy-scoped dashboard analytics, inventory management views, reservation queues, onboarding, and ownership checks.
/// </summary>
public interface IPharmacyDashboardService
{
    Task<PharmacyScopeStatus> VerifyPharmacyOwnershipAsync(
        string ownerUserId,
        int pharmacyId,
        int? inventoryRecordId = null,
        CancellationToken cancellationToken = default);

    Task<PharmacyScopeStatus> VerifyReservationOwnershipAsync(
        string ownerUserId,
        int pharmacyId,
        int reservationId,
        CancellationToken cancellationToken = default);

    Task<PharmacyScopeResult<PharmacyOverviewViewModel>> GetOverviewAsync(
        string ownerUserId,
        int? pharmacyId,
        CancellationToken cancellationToken = default);

    Task<PharmacyScopeResult<PharmacyInventoryPageViewModel>> GetInventoryAsync(
        string ownerUserId,
        int? pharmacyId,
        CancellationToken cancellationToken = default);

    Task<PharmacyScopeResult<PharmacyReservationsPageViewModel>> GetReservationsAsync(
        string ownerUserId,
        int? pharmacyId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Pharmacy>> RegisterPharmacyAsync(
        string ownerUserId,
        string ownerEmail,
        RegisterPharmacyInputViewModel input,
        CancellationToken cancellationToken = default);
}
