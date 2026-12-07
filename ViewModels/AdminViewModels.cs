using System.ComponentModel.DataAnnotations;
using Tawafar_v1.Models;

namespace Tawafar_v1.ViewModels;

public sealed class AdminHeaderViewModel
{
    public string ActiveTab { get; init; } = "Overview";
    public int PendingVerificationsCount { get; init; }
    public int OpenOrEscalatedIncidentsCount { get; init; }
    public int ActiveReservationsCount { get; init; }
    public int LowReliabilityVerifiedPharmaciesCount { get; init; }
    public int PendingMedicinesCount { get; init; }
}

public sealed class AdminNeedsReviewPharmacyViewModel
{
    public int PharmacyId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string LicenseNumber { get; init; } = string.Empty;
    public string Governorate { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public VerificationStatus VerificationStatus { get; init; }
    public double ReliabilityScore { get; init; }
    public int OpenIncidentsCount { get; init; }
    public int UnderReviewItemsCount { get; init; }
    public IReadOnlyList<string> Reasons { get; init; } = [];
}

public sealed class AdminOverviewViewModel
{
    public AdminHeaderViewModel Header { get; init; } = new();
    public IReadOnlyList<AdminNeedsReviewPharmacyViewModel> NeedsReviewPharmacies { get; init; } = [];
}

public sealed class AdminPharmacyItemViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string LicenseNumber { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Governorate { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string OwnerName { get; init; } = string.Empty;
    public string OwnerEmail { get; init; } = string.Empty;
    public VerificationStatus VerificationStatus { get; init; }
    public double ReliabilityScore { get; init; }
    public double InventoryAccuracyScore { get; init; }
    public int ValidInteractionCount { get; init; }
    public DateTime CreatedAtLocal { get; init; }
}

public sealed class AdminPharmaciesViewModel
{
    public AdminHeaderViewModel Header { get; init; } = new();
    public VerificationStatus? SelectedStatus { get; init; }
    public IReadOnlyList<AdminPharmacyItemViewModel> Pharmacies { get; init; } = [];
    public int TotalCount { get; init; }
    public int PendingCount { get; init; }
    public int VerifiedCount { get; init; }
    public int RejectedCount { get; init; }
    public int SuspendedCount { get; init; }
}

public sealed class UpdatePharmacyStatusInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required]
    public VerificationStatus TargetStatus { get; set; }

    [Required(ErrorMessage = "A reason note is required.")]
    [StringLength(500, MinimumLength = 3, ErrorMessage = "Reason note must be between 3 and 500 characters.")]
    public string Reason { get; set; } = string.Empty;

    public VerificationStatus? ReturnFilter { get; set; }
}

public sealed class AdminIncidentItemViewModel
{
    public int Id { get; init; }
    public int PharmacyId { get; init; }
    public string PharmacyName { get; init; } = string.Empty;
    public string PharmacyDistrict { get; init; } = string.Empty;
    public int MedicineId { get; init; }
    public string MedicineNameEn { get; init; } = string.Empty;
    public string MedicineNameAr { get; init; } = string.Empty;
    public string MedicineStrength { get; init; } = string.Empty;
    public int Level { get; init; }
    public IncidentState State { get; init; }
    public int ReportCount { get; init; }
    public bool InventoryIsUnderReview { get; init; }
    public AvailabilityStatus? InventoryStatus { get; init; }
    public DateTime CreatedAtLocal { get; init; }
    public DateTime? ResolvedAtLocal { get; init; }
}

public sealed class AdminIncidentsViewModel
{
    public AdminHeaderViewModel Header { get; init; } = new();
    public IncidentState? SelectedState { get; init; }
    public IReadOnlyList<AdminIncidentItemViewModel> Incidents { get; init; } = [];
}

public sealed class ResolveIncidentInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int IncidentId { get; set; }

    [Required]
    public IncidentState TargetState { get; set; }

    [Required(ErrorMessage = "A reason note is required.")]
    [StringLength(500, MinimumLength = 3, ErrorMessage = "Reason note must be between 3 and 500 characters.")]
    public string Reason { get; set; } = string.Empty;

    public IncidentState? ReturnFilter { get; set; }
}

public sealed class AdminMedicineItemViewModel
{
    public int Id { get; init; }
    public string NameEn { get; init; } = string.Empty;
    public string NameAr { get; init; } = string.Empty;
    public string GenericName { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string DosageForm { get; init; } = string.Empty;
    public string PackageSize { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string CategoryNameEn { get; init; } = string.Empty;
    public PrescriptionType PrescriptionType { get; init; }
    public bool IsActive { get; init; }
    public bool IsPharmacyRequested { get; init; }
    public string? RequestedBySummary { get; init; }
    public string? PharmacySuggestedClass { get; init; }
    public int StockedPharmaciesCount { get; init; }
    public int ReservationCount { get; init; }
}

public sealed class AdminCategoryOptionViewModel
{
    public int Id { get; init; }
    public string NameEn { get; init; } = string.Empty;
    public string NameAr { get; init; } = string.Empty;
}

public sealed class AddMedicineInputViewModel
{
    [Required(ErrorMessage = "English name is required.")]
    [StringLength(200)]
    public string NameEn { get; set; } = string.Empty;

    [Required(ErrorMessage = "Arabic name is required.")]
    [StringLength(200)]
    public string NameAr { get; set; } = string.Empty;

    [Required(ErrorMessage = "Generic name is required.")]
    [StringLength(200)]
    public string GenericName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Strength is required.")]
    [StringLength(80)]
    public string Strength { get; set; } = string.Empty;

    [Required(ErrorMessage = "Dosage form is required.")]
    [StringLength(80)]
    public string DosageForm { get; set; } = string.Empty;

    [Required(ErrorMessage = "Package size is required.")]
    [StringLength(80)]
    public string PackageSize { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
    public int CategoryId { get; set; }

    [Required]
    public PrescriptionType PrescriptionType { get; set; } = PrescriptionType.OTC;
}

public sealed class ReviewAndApproveMedicineInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int MedicineId { get; set; }

    [Required(ErrorMessage = "Arabic name is required before approving.")]
    [StringLength(200)]
    public string NameAr { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
    public int CategoryId { get; set; }

    [Required]
    public PrescriptionType PrescriptionType { get; set; } = PrescriptionType.PrescriptionOnly;

    [StringLength(300)]
    public string? ReviewNote { get; set; }

    public string? SearchTerm { get; set; }
    public bool? ActiveFilter { get; set; }
}

public sealed class UpdateMedicineRegulatoryClassInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int MedicineId { get; set; }

    [Required]
    public PrescriptionType PrescriptionType { get; set; } = PrescriptionType.PrescriptionOnly;

    [StringLength(300)]
    public string? Reason { get; set; }

    public string? SearchTerm { get; set; }
    public bool? ActiveFilter { get; set; }
}

public sealed class AdminMedicinesViewModel
{
    public AdminHeaderViewModel Header { get; init; } = new();
    public string? SearchTerm { get; init; }
    public bool? ActiveFilter { get; init; }
    public int TotalCount { get; init; }
    public int PendingCount { get; init; }
    public int ActiveCount { get; init; }
    public IReadOnlyList<AdminMedicineItemViewModel> Medicines { get; init; } = [];
    public IReadOnlyList<AdminCategoryOptionViewModel> Categories { get; init; } = [];
    public AddMedicineInputViewModel NewMedicine { get; init; } = new();
}

public sealed class AdminAuditLogItemViewModel
{
    public int Id { get; init; }
    public DateTime CreatedAtLocal { get; init; }
    public string ActorEmail { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string TargetEntity { get; init; } = string.Empty;
    public string TargetId { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;
}

public sealed class AdminAuditLogsViewModel
{
    public AdminHeaderViewModel Header { get; init; } = new();
    public IReadOnlyList<AdminAuditLogItemViewModel> Logs { get; init; } = [];
    public int CurrentPage { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public int TotalCount { get; init; }
    public int TotalPages { get; init; } = 1;
}
