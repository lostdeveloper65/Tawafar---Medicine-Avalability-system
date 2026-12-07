using System.ComponentModel.DataAnnotations;
using Tawafar_v1.Models;

namespace Tawafar_v1.ViewModels;

public sealed class PharmacySelectorItemViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Governorate { get; init; } = string.Empty;
    public VerificationStatus VerificationStatus { get; init; }
}

public sealed class PharmacyDashboardHeaderViewModel
{
    public int PharmacyId { get; init; }
    public string PharmacyName { get; init; } = string.Empty;
    public string LicenseNumber { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Governorate { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public VerificationStatus VerificationStatus { get; init; }
    public string ActiveTab { get; init; } = "Overview";

    public int TotalInventoryCount { get; init; }
    public int StaleOrUnderReviewCount { get; init; }
    public int PendingReservationsCount { get; init; }
    public int ActiveReservationsCount { get; init; }

    public IReadOnlyList<PharmacySelectorItemViewModel> OwnedPharmacies { get; init; } = [];
}

public sealed class PharmacyReliabilityBreakdownViewModel
{
    public double ReliabilityScore { get; init; }
    public double InventoryAccuracy { get; init; }
    public double FulfillmentRate { get; init; }
    public double NonCancellationRate { get; init; }
    public double UpdateActivityScore { get; init; }
    public double CustomerRatings { get; init; }
    public int ValidInteractionCount { get; init; }
    public bool IsNewPharmacy { get; init; }
}

public sealed class PharmacyAlertItemViewModel
{
    public string AlertType { get; init; } = string.Empty;
    public int? IncidentId { get; init; }
    public int? InventoryRecordId { get; init; }
    public int MedicineId { get; init; }
    public string MedicineNameEn { get; init; } = string.Empty;
    public string MedicineNameAr { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string SeverityBadgeClass { get; init; } = "bg-warning text-dark";
    public string SeverityLabel { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public DateTime TimestampLocal { get; init; }
    public bool CanConfirmNow => InventoryRecordId.HasValue;
}

public sealed class PharmacyOverviewViewModel
{
    public bool HasPharmacy { get; init; } = true;
    public RegisterPharmacyInputViewModel OnboardingForm { get; set; } = new();
    public PharmacyDashboardHeaderViewModel Header { get; init; } = new();
    public PharmacyReliabilityBreakdownViewModel Reliability { get; init; } = new();
    public int PendingReservationsCount { get; init; }
    public int ConfirmedReservationsCount { get; init; }
    public int StaleOrUnderReviewCount { get; init; }
    public int OpenIncidentsCount { get; init; }
    public int TotalInventoryCount { get; init; }
    public IReadOnlyList<PharmacyAlertItemViewModel> Alerts { get; init; } = [];
}

public sealed class RegisterPharmacyInputViewModel
{
    [Required(ErrorMessage = "Pharmacy name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Pharmacy name must be between 2 and 200 characters.")]
    [Display(Name = "Pharmacy Name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "License number is required.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "License number must be between 3 and 80 characters.")]
    [Display(Name = "License Number")]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "City is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "City must be between 2 and 100 characters.")]
    [Display(Name = "City")]
    public string City { get; set; } = string.Empty;

    [Required(ErrorMessage = "Street address is required.")]
    [StringLength(300, MinimumLength = 5, ErrorMessage = "Address must be between 5 and 300 characters.")]
    [Display(Name = "Address")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Pharmacy phone number is required.")]
    [StringLength(30, ErrorMessage = "Phone number cannot exceed 30 characters.")]
    [RegularExpression(ValidationPatterns.PhoneRegex, ErrorMessage = ValidationPatterns.PhoneErrorMessage)]
    [Display(Name = "Phone")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Opening time is required.")]
    [DataType(DataType.Time)]
    [Display(Name = "Opening Time")]
    public TimeSpan OpeningTime { get; set; } = new(9, 0, 0);

    [Required(ErrorMessage = "Closing time is required.")]
    [DataType(DataType.Time)]
    [Display(Name = "Closing Time")]
    public TimeSpan ClosingTime { get; set; } = new(23, 0, 0);
}

public sealed class PharmacyInventoryItemViewModel
{
    public int InventoryRecordId { get; init; }
    public int MedicineId { get; init; }
    public string MedicineNameEn { get; init; } = string.Empty;
    public string MedicineNameAr { get; init; } = string.Empty;
    public string GenericName { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string DosageForm { get; init; } = string.Empty;
    public string PackageSize { get; init; } = string.Empty;
    public PrescriptionType PrescriptionType { get; init; }

    public int Quantity { get; init; }
    public int LowStockThreshold { get; init; }
    public AvailabilityStatus EffectiveStatus { get; init; }
    public string? StatusReason { get; init; }
    public string FreshnessLabel { get; init; } = string.Empty;
    public string FreshnessText { get; init; } = string.Empty;
    public DateTime LastUpdatedLocal { get; init; }
    public DateTime? LastVerifiedLocal { get; init; }
    public bool IsUnderReview { get; init; }
    public string? UnknownReason { get; init; }
    public bool IsStaleOrUnknown { get; init; }
}

public sealed class CatalogMedicineOptionViewModel
{
    public int Id { get; init; }
    public string NameEn { get; init; } = string.Empty;
    public string NameAr { get; init; } = string.Empty;
    public string GenericName { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string DosageForm { get; init; } = string.Empty;
    public string PackageSize { get; init; } = string.Empty;
    public string CategoryNameEn { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public PrescriptionType PrescriptionType { get; init; }
    public bool AlreadyInInventory { get; init; }
}

public sealed class PharmacyInventoryCategoryOptionViewModel
{
    public int Id { get; init; }
    public string NameEn { get; init; } = string.Empty;
    public string NameAr { get; init; } = string.Empty;
}

public sealed class PharmacyInventoryPageViewModel
{
    public PharmacyDashboardHeaderViewModel Header { get; init; } = new();
    public IReadOnlyList<PharmacyInventoryItemViewModel> Items { get; init; } = [];
    public IReadOnlyList<CatalogMedicineOptionViewModel> CatalogMedicines { get; init; } = [];
    public IReadOnlyList<PharmacyInventoryCategoryOptionViewModel> Categories { get; init; } = [];
}

public sealed class RequestMedicineInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required(ErrorMessage = "English / Brand name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Medicine English name must be between 2 and 200 characters.")]
    public string NameEn { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "Arabic name cannot exceed 200 characters.")]
    public string? NameAr { get; set; }

    [Required(ErrorMessage = "Generic name is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Generic name must be between 2 and 200 characters.")]
    public string GenericName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Strength is required.")]
    [StringLength(80, ErrorMessage = "Strength cannot exceed 80 characters.")]
    public string Strength { get; set; } = string.Empty;

    [Required(ErrorMessage = "Dosage form is required.")]
    [StringLength(80, ErrorMessage = "Dosage form cannot exceed 80 characters.")]
    public string DosageForm { get; set; } = string.Empty;

    [StringLength(80, ErrorMessage = "Package size cannot exceed 80 characters.")]
    public string? PackageSize { get; set; }

    [Required(ErrorMessage = "Please select a category.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a valid category.")]
    public int CategoryId { get; set; }

    public PrescriptionType SuggestedPrescriptionType { get; set; } = PrescriptionType.PrescriptionOnly;
}

public sealed class PharmacyReservationItemViewModel
{
    public int ReservationId { get; init; }
    public int PharmacyId { get; init; }
    public int MedicineId { get; init; }

    public string CustomerName { get; init; } = string.Empty;
    public string CustomerEmail { get; init; } = string.Empty;

    public string MedicineNameEn { get; init; } = string.Empty;
    public string MedicineNameAr { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string DosageForm { get; init; } = string.Empty;
    public PrescriptionType PrescriptionType { get; init; }

    public int Quantity { get; init; }
    public ReservationStatus Status { get; init; }
    public DateTime CreatedAtLocal { get; init; }
    public DateTime ExpiresAtLocal { get; init; }
    public bool IsWindowExpired { get; init; }
    public string? CancelReason { get; init; }
}

public sealed class PharmacyReservationsPageViewModel
{
    public PharmacyDashboardHeaderViewModel Header { get; init; } = new();
    public IReadOnlyList<PharmacyReservationItemViewModel> Reservations { get; init; } = [];
}

public sealed class UpsertInventoryInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required(ErrorMessage = "Please select a medicine.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a valid medicine.")]
    public int MedicineId { get; set; }

    [Required]
    [Range(0, 100000, ErrorMessage = "Quantity must be between 0 and 100,000.")]
    public int Quantity { get; set; }

    [Required]
    [Range(0, 10000, ErrorMessage = "Low stock threshold must be between 0 and 10,000.")]
    public int LowStockThreshold { get; set; } = 5;
}

public sealed class FulfillReservationInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int ReservationId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required(ErrorMessage = "Please enter the 4-digit pickup code.")]
    [RegularExpression(@"^\d{4}$", ErrorMessage = "Pickup code must be a 4-digit number.")]
    public string PickupCode { get; set; } = string.Empty;
}

public sealed class CancelPharmacyReservationInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int ReservationId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required(ErrorMessage = "A cancellation reason is required.")]
    [StringLength(300, MinimumLength = 3, ErrorMessage = "Cancellation reason must be between 3 and 300 characters.")]
    public string CancelReason { get; set; } = string.Empty;
}
