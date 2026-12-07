using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

/// <summary>
/// Implements inventory status derivation, upserts, confirmations, medicine requests, and incident resolution.
/// </summary>
public sealed class InventoryService(
    ApplicationDbContext context,
    IAuditService auditService) : IInventoryService
{
    private readonly ApplicationDbContext _context = context;
    private readonly IAuditService _auditService = auditService;

    public AvailabilityStatus DeriveStatus(int quantity, int lowStockThreshold = 5)
    {
        if (quantity <= 0)
        {
            return AvailabilityStatus.OutOfStock;
        }

        return quantity <= lowStockThreshold
            ? AvailabilityStatus.LowStock
            : AvailabilityStatus.Available;
    }

    public async Task<ServiceResult<InventoryRecord>> UpsertInventoryAsync(
        int pharmacyId,
        int medicineId,
        int quantity,
        int lowStockThreshold,
        string actorUserId,
        string actorEmail)
    {
        if (quantity < 0)
        {
            return ServiceResult<InventoryRecord>.Failure("Quantity cannot be negative.");
        }

        if (lowStockThreshold < 0)
        {
            return ServiceResult<InventoryRecord>.Failure("Low stock threshold cannot be negative.");
        }

        var pharmacyExists = await _context.Pharmacies.AnyAsync(p => p.Id == pharmacyId);
        if (!pharmacyExists)
        {
            return ServiceResult<InventoryRecord>.Failure("Pharmacy not found.");
        }

        var medicine = await _context.Medicines
            .AsNoTracking()
            .Select(m => new { m.Id, m.IsActive })
            .FirstOrDefaultAsync(m => m.Id == medicineId);
        if (medicine is null)
        {
            return ServiceResult<InventoryRecord>.Failure("Medicine not found.");
        }

        var now = DateTime.UtcNow;
        var derivedStatus = DeriveStatus(quantity, lowStockThreshold);

        return await _context.ExecuteRetryableAsync(async () =>
        {
            var record = await _context.InventoryRecords
                .FirstOrDefaultAsync(i => i.PharmacyId == pharmacyId && i.MedicineId == medicineId);

            var isNew = record is null;
            if (isNew && !medicine.IsActive)
            {
                return ServiceResult<InventoryRecord>.Failure(
                    "This medicine is pending Admin regulatory review or inactive and cannot be added to stock yet.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            if (record is null)
            {
                record = new InventoryRecord
                {
                    PharmacyId = pharmacyId,
                    MedicineId = medicineId,
                    Quantity = quantity,
                    LowStockThreshold = lowStockThreshold,
                    Status = derivedStatus,
                    UnknownReason = null,
                    LastUpdated = now,
                    LastVerified = null,
                    IsUnderReview = false
                };
                _context.InventoryRecords.Add(record);
            }
            else
            {
                record.Quantity = quantity;
                record.LowStockThreshold = lowStockThreshold;
                record.Status = derivedStatus;
                record.UnknownReason = null;
                record.LastUpdated = now;
                record.IsUnderReview = false;
            }

            var resolvedCount = await ResolveOpenIncidentsAsync(pharmacyId, medicineId, now);

            await _context.SaveChangesAsync();

            var details = $"Pharmacy #{pharmacyId}, Medicine #{medicineId}: Quantity={quantity}, Threshold={lowStockThreshold}, Status={derivedStatus}, ResolvedIncidents={resolvedCount}.";
            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                isNew ? "InventoryCreated" : "InventoryUpdated",
                "InventoryRecord",
                record.Id.ToString(),
                details);

            await transaction.CommitAsync();
            return ServiceResult<InventoryRecord>.Success(record);
        });
    }

    public async Task<ServiceResult<int>> ConfirmInventoryAsync(
        int pharmacyId,
        int? inventoryRecordId,
        string actorUserId,
        string actorEmail)
    {
        var pharmacyExists = await _context.Pharmacies.AnyAsync(p => p.Id == pharmacyId);
        if (!pharmacyExists)
        {
            return ServiceResult<int>.Failure("Pharmacy not found.");
        }

        var now = DateTime.UtcNow;

        return await _context.ExecuteRetryableAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            if (inventoryRecordId.HasValue)
            {
                var record = await _context.InventoryRecords
                    .FirstOrDefaultAsync(i => i.Id == inventoryRecordId.Value && i.PharmacyId == pharmacyId);

                if (record is null)
                {
                    return ServiceResult<int>.Failure("Inventory record not found for this pharmacy.");
                }

                record.LastVerified = now;
                record.IsUnderReview = false;
                record.UnknownReason = null;
                record.Status = DeriveStatus(record.Quantity, record.LowStockThreshold);

                var resolvedCount = await ResolveOpenIncidentsAsync(pharmacyId, record.MedicineId, now);

                await _context.SaveChangesAsync();

                await _auditService.LogAsync(
                    actorUserId,
                    actorEmail,
                    "InventoryConfirmed",
                    "InventoryRecord",
                    record.Id.ToString(),
                    $"Confirmed stock for Pharmacy #{pharmacyId}, Medicine #{record.MedicineId} without changing quantity. Status={record.Status}, ResolvedIncidents={resolvedCount}.");

                await transaction.CommitAsync();
                return ServiceResult<int>.Success(1);
            }

            var records = await _context.InventoryRecords
                .Where(i => i.PharmacyId == pharmacyId)
                .ToListAsync();

            if (records.Count == 0)
            {
                return ServiceResult<int>.Failure("No inventory records found for this pharmacy.");
            }

            foreach (var record in records)
            {
                record.LastVerified = now;
                record.IsUnderReview = false;
                record.UnknownReason = null;
                record.Status = DeriveStatus(record.Quantity, record.LowStockThreshold);
            }

            var allResolvedCount = await ResolveOpenIncidentsAsync(pharmacyId, medicineId: null, now);

            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                "InventoryBulkConfirmed",
                "Pharmacy",
                pharmacyId.ToString(),
                $"Confirmed all {records.Count} inventory items for Pharmacy #{pharmacyId}. ResolvedIncidents={allResolvedCount}.");

            await transaction.CommitAsync();
            return ServiceResult<int>.Success(records.Count);
        });
    }

    public async Task<ServiceResult<Medicine>> RequestMedicineAsync(
        RequestMedicineInputViewModel input,
        string actorUserId,
        string actorEmail,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var nameEn = input.NameEn.Trim();
        var genericName = input.GenericName.Trim();
        var strength = input.Strength.Trim();
        var dosageForm = input.DosageForm.Trim();

        if (string.IsNullOrWhiteSpace(nameEn)
            || string.IsNullOrWhiteSpace(genericName)
            || string.IsNullOrWhiteSpace(strength)
            || string.IsNullOrWhiteSpace(dosageForm))
        {
            return ServiceResult<Medicine>.Failure("Please complete all required medicine fields.");
        }

        var nameAr = string.IsNullOrWhiteSpace(input.NameAr) ? nameEn : input.NameAr.Trim();
        var packageSize = string.IsNullOrWhiteSpace(input.PackageSize) ? "Standard Pack" : input.PackageSize.Trim();

        var pharmacy = await _context.Pharmacies
            .AsNoTracking()
            .Select(p => new { p.Id, p.Name })
            .FirstOrDefaultAsync(p => p.Id == input.PharmacyId, cancellationToken);

        if (pharmacy is null)
        {
            return ServiceResult<Medicine>.Failure("Pharmacy not found.");
        }

        var category = await _context.Categories
            .AsNoTracking()
            .Select(c => new { c.Id, c.NameEn })
            .FirstOrDefaultAsync(c => c.Id == input.CategoryId, cancellationToken);

        if (category is null)
        {
            return ServiceResult<Medicine>.Failure("Selected category was not found.");
        }

        var suggestedClass = Enum.IsDefined(input.SuggestedPrescriptionType)
            ? input.SuggestedPrescriptionType
            : PrescriptionType.PrescriptionOnly;

        return await _context.ExecuteRetryableAsync(async ct =>
        {
            var nameLower = nameEn.ToLowerInvariant();
            var strengthLower = strength.ToLowerInvariant();
            var formLower = dosageForm.ToLowerInvariant();

            var existing = await _context.Medicines
                .AsNoTracking()
                .Select(m => new { m.Id, m.NameEn, m.Strength, m.DosageForm, m.IsActive })
                .FirstOrDefaultAsync(m =>
                    m.NameEn.ToLower() == nameLower
                    && m.Strength.ToLower() == strengthLower
                    && m.DosageForm.ToLower() == formLower, ct);

            if (existing is not null)
            {
                return ServiceResult<Medicine>.Failure(existing.IsActive
                    ? $"'{existing.NameEn}' ({existing.Strength} {existing.DosageForm}) already exists in the active catalog. Add it directly from 'Add Medicine to My Stock'."
                    : $"'{existing.NameEn}' ({existing.Strength} {existing.DosageForm}) has already been requested and is pending Admin regulatory review.");
            }

            // Pharmacies can never publish live or override live regulatory status directly.
            var medicine = new Medicine
            {
                NameEn = Truncate(nameEn, 200),
                NameAr = Truncate(nameAr, 200),
                GenericName = Truncate(genericName, 200),
                Strength = Truncate(strength, 80),
                DosageForm = Truncate(dosageForm, 80),
                PackageSize = Truncate(packageSize, 80),
                CategoryId = category.Id,
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                IsActive = false
            };

            await using var transaction = await _context.Database.BeginTransactionAsync(ct);

            _context.Medicines.Add(medicine);
            await _context.SaveChangesAsync(ct);

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                "MedicineRequested",
                "Medicine",
                medicine.Id.ToString(),
                $"SuggestedClass={suggestedClass} | Pharmacy #{pharmacy.Id} ('{pharmacy.Name}') requested '{medicine.NameEn}' ({medicine.NameAr}), Generic='{medicine.GenericName}', {medicine.Strength} {medicine.DosageForm} ({medicine.PackageSize}), Category='{category.NameEn}'. Saved safely as IsActive=false, PrescriptionType=PrescriptionOnly pending Admin regulatory review.");

            await transaction.CommitAsync(ct);
            return ServiceResult<Medicine>.Success(medicine);
        }, cancellationToken);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private async Task<int> ResolveOpenIncidentsAsync(int pharmacyId, int? medicineId, DateTime resolvedAt)
    {
        var query = _context.InconsistencyIncidents
            .Where(i => i.PharmacyId == pharmacyId
                     && (i.State == IncidentState.Open || i.State == IncidentState.Escalated));

        if (medicineId.HasValue)
        {
            query = query.Where(i => i.MedicineId == medicineId.Value);
        }

        var incidents = await query.ToListAsync();
        foreach (var incident in incidents)
        {
            incident.State = IncidentState.Resolved;
            incident.ResolvedAt = resolvedAt;
        }

        return incidents.Count;
    }
}
