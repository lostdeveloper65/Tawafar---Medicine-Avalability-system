using Tawafar_v1.Models;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

/// <summary>
/// Provides Admin Panel queries, pharmacy verification workflows, incident resolution, catalog management, and audit viewing.
/// </summary>
public interface IAdminService
{
    Task<AdminOverviewViewModel> GetOverviewAsync(CancellationToken cancellationToken = default);

    Task<AdminPharmaciesViewModel> GetPharmaciesAsync(
        VerificationStatus? statusFilter,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Pharmacy>> UpdatePharmacyStatusAsync(
        int pharmacyId,
        VerificationStatus targetStatus,
        string reason,
        string actorUserId,
        string actorEmail);

    Task<AdminIncidentsViewModel> GetIncidentsAsync(
        IncidentState? stateFilter,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<InconsistencyIncident>> ResolveOrDismissIncidentAsync(
        int incidentId,
        IncidentState targetState,
        string reason,
        string actorUserId,
        string actorEmail);

    Task<AdminMedicinesViewModel> GetMedicinesAsync(
        string? searchTerm,
        bool? activeFilter,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Medicine>> AddMedicineAsync(
        AddMedicineInputViewModel input,
        string actorUserId,
        string actorEmail);

    Task<ServiceResult<Medicine>> ToggleMedicineStatusAsync(
        int medicineId,
        string actorUserId,
        string actorEmail);

    Task<ServiceResult<Medicine>> ReviewAndApproveMedicineAsync(
        ReviewAndApproveMedicineInputViewModel input,
        string actorUserId,
        string actorEmail);

    Task<ServiceResult<Medicine>> UpdateMedicineRegulatoryClassAsync(
        UpdateMedicineRegulatoryClassInputViewModel input,
        string actorUserId,
        string actorEmail);

    Task<AdminAuditLogsViewModel> GetAuditLogsAsync(
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);
}
