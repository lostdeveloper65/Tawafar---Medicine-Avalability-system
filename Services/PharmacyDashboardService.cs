using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

/// <summary>
/// Implements pharmacy-owner-scoped queries, alerts, inventory projections, and reservation queue ordering.
/// </summary>
public sealed class PharmacyDashboardService(
    ApplicationDbContext context,
    IRankingService rankingService,
    ITrustService trustService,
    IAuditService auditService) : IPharmacyDashboardService
{
    private static readonly IReadOnlyDictionary<string, (string Governorate, string District, double Lat, double Lng)> KnownEgyptLocations =
        new Dictionary<string, (string, string, double, double)>(StringComparer.OrdinalIgnoreCase)
        {
            ["nasr city"] = ("Cairo", "Nasr City", 30.0561, 31.3301),
            ["maadi"] = ("Cairo", "Maadi", 29.9602, 31.2569),
            ["heliopolis"] = ("Cairo", "Heliopolis", 30.0875, 31.3292),
            ["new cairo"] = ("Cairo", "New Cairo", 30.0074, 31.4913),
            ["cairo"] = ("Cairo", "Cairo", 30.0444, 31.2357),
            ["shubra el-kheima"] = ("Qalyubia", "Shubra El-Kheima", 30.1286, 31.2422),
            ["shubra"] = ("Qalyubia", "Shubra El-Kheima", 30.1286, 31.2422),
            ["banha"] = ("Qalyubia", "Banha", 30.4660, 31.1848),
            ["benha"] = ("Qalyubia", "Banha", 30.4660, 31.1848),
            ["qalyub"] = ("Qalyubia", "Qalyub", 30.1792, 31.2063),
            ["qaha"] = ("Qalyubia", "Qaha", 30.2833, 31.2000),
            ["qalyubia"] = ("Qalyubia", "Qalyubia", 30.1792, 31.2063),
            ["giza"] = ("Giza", "Giza", 30.0131, 31.2089),
            ["dokki"] = ("Giza", "Dokki", 30.0385, 31.2116),
            ["mohandessin"] = ("Giza", "Mohandessin", 30.0561, 31.2000),
            ["6th of october"] = ("Giza", "6th of October", 29.9722, 30.9425),
            ["alexandria"] = ("Alexandria", "Alexandria", 31.2001, 29.9187),
            ["mansoura"] = ("Dakahlia", "Mansoura", 31.0409, 31.3785),
            ["tanta"] = ("Gharbia", "Tanta", 30.7865, 31.0004)
        };

    private readonly ApplicationDbContext _context = context;
    private readonly IRankingService _rankingService = rankingService;
    private readonly ITrustService _trustService = trustService;
    private readonly IAuditService _auditService = auditService;

    public async Task<PharmacyScopeStatus> VerifyPharmacyOwnershipAsync(
        string ownerUserId,
        int pharmacyId,
        int? inventoryRecordId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerUserId) || pharmacyId <= 0)
        {
            return PharmacyScopeStatus.Forbidden;
        }

        var pharmacy = await _context.Pharmacies
            .AsNoTracking()
            .Select(p => new { p.Id, p.OwnerUserId })
            .FirstOrDefaultAsync(p => p.Id == pharmacyId, cancellationToken);

        if (pharmacy is null)
        {
            return PharmacyScopeStatus.NotFound;
        }

        if (!string.Equals(pharmacy.OwnerUserId, ownerUserId, StringComparison.Ordinal))
        {
            return PharmacyScopeStatus.Forbidden;
        }

        if (inventoryRecordId.HasValue)
        {
            var record = await _context.InventoryRecords
                .AsNoTracking()
                .Select(i => new { i.Id, i.PharmacyId, OwnerUserId = i.Pharmacy.OwnerUserId })
                .FirstOrDefaultAsync(i => i.Id == inventoryRecordId.Value, cancellationToken);

            if (record is null)
            {
                return PharmacyScopeStatus.NotFound;
            }

            if (!string.Equals(record.OwnerUserId, ownerUserId, StringComparison.Ordinal)
                || record.PharmacyId != pharmacyId)
            {
                return PharmacyScopeStatus.Forbidden;
            }
        }

        return PharmacyScopeStatus.Success;
    }

    public async Task<PharmacyScopeStatus> VerifyReservationOwnershipAsync(
        string ownerUserId,
        int pharmacyId,
        int reservationId,
        CancellationToken cancellationToken = default)
    {
        var pharmacyScope = await VerifyPharmacyOwnershipAsync(
            ownerUserId,
            pharmacyId,
            inventoryRecordId: null,
            cancellationToken);

        if (pharmacyScope != PharmacyScopeStatus.Success)
        {
            return pharmacyScope;
        }

        var reservation = await _context.Reservations
            .AsNoTracking()
            .Select(r => new { r.Id, r.PharmacyId, OwnerUserId = r.Pharmacy.OwnerUserId })
            .FirstOrDefaultAsync(r => r.Id == reservationId, cancellationToken);

        if (reservation is null)
        {
            return PharmacyScopeStatus.NotFound;
        }

        if (!string.Equals(reservation.OwnerUserId, ownerUserId, StringComparison.Ordinal)
            || reservation.PharmacyId != pharmacyId)
        {
            return PharmacyScopeStatus.Forbidden;
        }

        return PharmacyScopeStatus.Success;
    }

    public async Task<PharmacyScopeResult<PharmacyOverviewViewModel>> GetOverviewAsync(
        string ownerUserId,
        int? pharmacyId,
        CancellationToken cancellationToken = default)
    {
        var resolution = await ResolvePharmacyAsync(ownerUserId, pharmacyId, cancellationToken);
        if (resolution.Status == PharmacyScopeStatus.NoPharmacyOwned)
        {
            var ownerPhone = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == ownerUserId)
                .Select(u => u.PhoneNumber)
                .FirstOrDefaultAsync(cancellationToken);

            return new PharmacyScopeResult<PharmacyOverviewViewModel>(
                PharmacyScopeStatus.Success,
                new PharmacyOverviewViewModel
                {
                    HasPharmacy = false,
                    OnboardingForm = new RegisterPharmacyInputViewModel
                    {
                        Phone = ownerPhone ?? string.Empty
                    }
                });
        }

        if (resolution.Status != PharmacyScopeStatus.Success || resolution.Pharmacy is null)
        {
            return new PharmacyScopeResult<PharmacyOverviewViewModel>(resolution.Status);
        }

        var pharmacy = resolution.Pharmacy;
        var utcNow = DateTime.UtcNow;

        var inventoryRecords = await _context.InventoryRecords
            .AsNoTracking()
            .Include(i => i.Medicine)
            .Where(i => i.PharmacyId == pharmacy.Id)
            .ToListAsync(cancellationToken);

        var openIncidents = await _context.InconsistencyIncidents
            .AsNoTracking()
            .Include(i => i.Medicine)
            .Where(i => i.PharmacyId == pharmacy.Id
                     && (i.State == IncidentState.Open || i.State == IncidentState.Escalated))
            .OrderByDescending(i => i.Level)
            .ThenByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        var breakdown = await _trustService.GetReliabilityBreakdownAsync(pharmacy.Id, cancellationToken)
            ?? new ReliabilityBreakdown(
                pharmacy.ReliabilityScore,
                pharmacy.InventoryAccuracyScore,
                65.0,
                65.0,
                0.0,
                85.0,
                pharmacy.ValidInteractionCount,
                pharmacy.ValidInteractionCount < 10);

        var header = await BuildHeaderAsync(
            pharmacy,
            resolution.OwnedPharmacies,
            "Overview",
            inventoryRecords,
            utcNow,
            cancellationToken);

        var inventoryByMedicine = inventoryRecords.ToDictionary(i => i.MedicineId);
        var alerts = new List<PharmacyAlertItemViewModel>();
        var alertedMedicineIds = new HashSet<int>();

        foreach (var incident in openIncidents)
        {
            inventoryByMedicine.TryGetValue(incident.MedicineId, out var matchedRecord);
            alertedMedicineIds.Add(incident.MedicineId);

            var isEscalated = incident.State == IncidentState.Escalated || incident.Level >= 2;
            alerts.Add(new PharmacyAlertItemViewModel
            {
                AlertType = "Incident",
                IncidentId = incident.Id,
                InventoryRecordId = matchedRecord?.Id,
                MedicineId = incident.MedicineId,
                MedicineNameEn = incident.Medicine.NameEn,
                MedicineNameAr = incident.Medicine.NameAr,
                Strength = incident.Medicine.Strength,
                SeverityBadgeClass = isEscalated ? "bg-danger" : "bg-warning text-dark",
                SeverityLabel = isEscalated ? $"Level {incident.Level} Escalated" : $"Level {incident.Level} Open",
                Description = $"{incident.ReportCount} customer Out-of-Stock report(s). Confirm stock or update quantity to resolve.",
                TimestampLocal = EgyptTimeHelper.UtcToEgyptLocal(incident.CreatedAt)
            });
        }

        foreach (var record in inventoryRecords)
        {
            var effectiveState = _rankingService.GetEffectiveState(record, utcNow);
            var isStale = effectiveState.Age > TimeSpan.FromHours(24);

            if (!record.IsUnderReview && !isStale)
            {
                continue;
            }

            if (alertedMedicineIds.Contains(record.MedicineId))
            {
                continue;
            }

            var isUnknownOrReview = record.IsUnderReview || effectiveState.EffectiveStatus == AvailabilityStatus.Unknown;
            alerts.Add(new PharmacyAlertItemViewModel
            {
                AlertType = "StaleOrUnknown",
                IncidentId = null,
                InventoryRecordId = record.Id,
                MedicineId = record.MedicineId,
                MedicineNameEn = record.Medicine.NameEn,
                MedicineNameAr = record.Medicine.NameAr,
                Strength = record.Medicine.Strength,
                SeverityBadgeClass = isUnknownOrReview ? "bg-secondary" : "bg-warning text-dark",
                SeverityLabel = record.IsUnderReview
                    ? "Under Review"
                    : effectiveState.EffectiveStatus == AvailabilityStatus.Unknown
                        ? "Unknown (>48h)"
                        : "Stale (>24h)",
                Description = $"{effectiveState.FreshnessText} — current stock: {record.Quantity} unit(s).",
                TimestampLocal = EgyptTimeHelper.UtcToEgyptLocal(effectiveState.ReferenceTimestamp)
            });
        }

        var confirmedCount = await _context.Reservations
            .AsNoTracking()
            .CountAsync(r => r.PharmacyId == pharmacy.Id && r.Status == ReservationStatus.Confirmed, cancellationToken);

        var viewModel = new PharmacyOverviewViewModel
        {
            HasPharmacy = true,
            Header = header,
            Reliability = new PharmacyReliabilityBreakdownViewModel
            {
                ReliabilityScore = breakdown.ReliabilityScore,
                InventoryAccuracy = breakdown.InventoryAccuracy,
                FulfillmentRate = breakdown.FulfillmentRate,
                NonCancellationRate = breakdown.NonCancellationRate,
                UpdateActivityScore = breakdown.UpdateActivityScore,
                CustomerRatings = breakdown.CustomerRatings,
                ValidInteractionCount = breakdown.ValidInteractionCount,
                IsNewPharmacy = breakdown.IsNewPharmacy
            },
            PendingReservationsCount = header.PendingReservationsCount,
            ConfirmedReservationsCount = confirmedCount,
            StaleOrUnderReviewCount = header.StaleOrUnderReviewCount,
            OpenIncidentsCount = openIncidents.Count,
            TotalInventoryCount = inventoryRecords.Count,
            Alerts = alerts
        };

        return new PharmacyScopeResult<PharmacyOverviewViewModel>(PharmacyScopeStatus.Success, viewModel);
    }

    public async Task<PharmacyScopeResult<PharmacyInventoryPageViewModel>> GetInventoryAsync(
        string ownerUserId,
        int? pharmacyId,
        CancellationToken cancellationToken = default)
    {
        var resolution = await ResolvePharmacyAsync(ownerUserId, pharmacyId, cancellationToken);
        if (resolution.Status != PharmacyScopeStatus.Success || resolution.Pharmacy is null)
        {
            return new PharmacyScopeResult<PharmacyInventoryPageViewModel>(resolution.Status);
        }

        var pharmacy = resolution.Pharmacy;
        var utcNow = DateTime.UtcNow;

        var inventoryRecords = await _context.InventoryRecords
            .AsNoTracking()
            .Include(i => i.Medicine)
            .Where(i => i.PharmacyId == pharmacy.Id)
            .OrderByDescending(i => i.IsUnderReview)
            .ThenBy(i => i.Medicine.NameEn)
            .ToListAsync(cancellationToken);

        var header = await BuildHeaderAsync(
            pharmacy,
            resolution.OwnedPharmacies,
            "Inventory",
            inventoryRecords,
            utcNow,
            cancellationToken);

        var stockedMedicineIds = inventoryRecords.Select(i => i.MedicineId).ToHashSet();

        var items = inventoryRecords.Select(record =>
        {
            var effectiveState = _rankingService.GetEffectiveState(record, utcNow);
            var isStaleOrUnknown = record.IsUnderReview || effectiveState.Age > TimeSpan.FromHours(24);

            return new PharmacyInventoryItemViewModel
            {
                InventoryRecordId = record.Id,
                MedicineId = record.MedicineId,
                MedicineNameEn = record.Medicine.NameEn,
                MedicineNameAr = record.Medicine.NameAr,
                GenericName = record.Medicine.GenericName,
                Strength = record.Medicine.Strength,
                DosageForm = record.Medicine.DosageForm,
                PackageSize = record.Medicine.PackageSize,
                PrescriptionType = record.Medicine.PrescriptionType,
                Quantity = record.Quantity,
                LowStockThreshold = record.LowStockThreshold,
                EffectiveStatus = effectiveState.EffectiveStatus,
                StatusReason = effectiveState.StatusReason,
                FreshnessLabel = effectiveState.FreshnessLabel,
                FreshnessText = effectiveState.FreshnessText,
                LastUpdatedLocal = EgyptTimeHelper.UtcToEgyptLocal(record.LastUpdated),
                LastVerifiedLocal = record.LastVerified.HasValue
                    ? EgyptTimeHelper.UtcToEgyptLocal(record.LastVerified.Value)
                    : null,
                IsUnderReview = record.IsUnderReview,
                UnknownReason = record.UnknownReason,
                IsStaleOrUnknown = isStaleOrUnknown
            };
        }).ToList();

        var catalogMedicines = await _context.Medicines
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.NameEn)
            .Select(m => new CatalogMedicineOptionViewModel
            {
                Id = m.Id,
                NameEn = m.NameEn,
                NameAr = m.NameAr,
                GenericName = m.GenericName,
                Strength = m.Strength,
                DosageForm = m.DosageForm,
                PackageSize = m.PackageSize,
                CategoryNameEn = m.Category.NameEn,
                DisplayName = $"{m.NameEn} — {m.Strength} ({m.DosageForm}, {m.PackageSize})",
                PrescriptionType = m.PrescriptionType,
                AlreadyInInventory = stockedMedicineIds.Contains(m.Id)
            })
            .ToListAsync(cancellationToken);

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.NameEn)
            .Select(c => new PharmacyInventoryCategoryOptionViewModel
            {
                Id = c.Id,
                NameEn = c.NameEn,
                NameAr = c.NameAr
            })
            .ToListAsync(cancellationToken);

        var viewModel = new PharmacyInventoryPageViewModel
        {
            Header = header,
            Items = items,
            CatalogMedicines = catalogMedicines,
            Categories = categories
        };

        return new PharmacyScopeResult<PharmacyInventoryPageViewModel>(PharmacyScopeStatus.Success, viewModel);
    }

    public async Task<PharmacyScopeResult<PharmacyReservationsPageViewModel>> GetReservationsAsync(
        string ownerUserId,
        int? pharmacyId,
        CancellationToken cancellationToken = default)
    {
        var resolution = await ResolvePharmacyAsync(ownerUserId, pharmacyId, cancellationToken);
        if (resolution.Status != PharmacyScopeStatus.Success || resolution.Pharmacy is null)
        {
            return new PharmacyScopeResult<PharmacyReservationsPageViewModel>(resolution.Status);
        }

        var pharmacy = resolution.Pharmacy;
        var utcNow = DateTime.UtcNow;

        var inventoryRecords = await _context.InventoryRecords
            .AsNoTracking()
            .Where(i => i.PharmacyId == pharmacy.Id)
            .ToListAsync(cancellationToken);

        var header = await BuildHeaderAsync(
            pharmacy,
            resolution.OwnedPharmacies,
            "Reservations",
            inventoryRecords,
            utcNow,
            cancellationToken);

        var reservationRows = await _context.Reservations
            .AsNoTracking()
            .Where(r => r.PharmacyId == pharmacy.Id)
            .Select(r => new
            {
                r.Id,
                r.PharmacyId,
                r.MedicineId,
                CustomerName = r.User.FullName,
                CustomerEmail = r.User.Email ?? string.Empty,
                MedicineNameEn = r.Medicine.NameEn,
                MedicineNameAr = r.Medicine.NameAr,
                r.Medicine.Strength,
                r.Medicine.DosageForm,
                r.Medicine.PrescriptionType,
                r.Quantity,
                r.Status,
                r.CreatedAt,
                r.ExpiresAt,
                r.CancelReason
            })
            .ToListAsync(cancellationToken);

        var orderedRows = reservationRows
            .OrderBy(r => r.Status switch
            {
                ReservationStatus.PendingConfirmation => 0,
                ReservationStatus.Confirmed => 1,
                _ => 2
            })
            .ThenByDescending(r => r.CreatedAt)
            .Select(r => new PharmacyReservationItemViewModel
            {
                ReservationId = r.Id,
                PharmacyId = r.PharmacyId,
                MedicineId = r.MedicineId,
                CustomerName = string.IsNullOrWhiteSpace(r.CustomerName) ? r.CustomerEmail : r.CustomerName,
                CustomerEmail = r.CustomerEmail,
                MedicineNameEn = r.MedicineNameEn,
                MedicineNameAr = r.MedicineNameAr,
                Strength = r.Strength,
                DosageForm = r.DosageForm,
                PrescriptionType = r.PrescriptionType,
                Quantity = r.Quantity,
                Status = r.Status,
                CreatedAtLocal = EgyptTimeHelper.UtcToEgyptLocal(r.CreatedAt),
                ExpiresAtLocal = EgyptTimeHelper.UtcToEgyptLocal(r.ExpiresAt),
                IsWindowExpired = (r.Status == ReservationStatus.PendingConfirmation
                                   || r.Status == ReservationStatus.Confirmed)
                                  && r.ExpiresAt <= utcNow,
                CancelReason = r.CancelReason
            })
            .ToList();

        var viewModel = new PharmacyReservationsPageViewModel
        {
            Header = header,
            Reservations = orderedRows
        };

        return new PharmacyScopeResult<PharmacyReservationsPageViewModel>(PharmacyScopeStatus.Success, viewModel);
    }

    private async Task<PharmacyDashboardHeaderViewModel> BuildHeaderAsync(
        Pharmacy pharmacy,
        IReadOnlyList<PharmacySelectorItemViewModel> ownedPharmacies,
        string activeTab,
        IReadOnlyList<InventoryRecord> inventoryRecords,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var staleOrReviewCount = inventoryRecords.Count(record =>
        {
            var state = _rankingService.GetEffectiveState(record, utcNow);
            return record.IsUnderReview || state.Age > TimeSpan.FromHours(24);
        });

        var pendingCount = await _context.Reservations
            .AsNoTracking()
            .CountAsync(r => r.PharmacyId == pharmacy.Id && r.Status == ReservationStatus.PendingConfirmation, cancellationToken);

        var confirmedCount = await _context.Reservations
            .AsNoTracking()
            .CountAsync(r => r.PharmacyId == pharmacy.Id && r.Status == ReservationStatus.Confirmed, cancellationToken);

        return new PharmacyDashboardHeaderViewModel
        {
            PharmacyId = pharmacy.Id,
            PharmacyName = pharmacy.Name,
            LicenseNumber = pharmacy.LicenseNumber,
            Address = pharmacy.Address,
            Governorate = pharmacy.Governorate,
            District = pharmacy.District,
            Phone = pharmacy.Phone,
            VerificationStatus = pharmacy.VerificationStatus,
            ActiveTab = activeTab,
            TotalInventoryCount = inventoryRecords.Count,
            StaleOrUnderReviewCount = staleOrReviewCount,
            PendingReservationsCount = pendingCount,
            ActiveReservationsCount = pendingCount + confirmedCount,
            OwnedPharmacies = ownedPharmacies
        };
    }

    private async Task<(PharmacyScopeStatus Status, Pharmacy? Pharmacy, IReadOnlyList<PharmacySelectorItemViewModel> OwnedPharmacies)>
        ResolvePharmacyAsync(
            string ownerUserId,
            int? requestedPharmacyId,
            CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ownerUserId))
        {
            return (PharmacyScopeStatus.Forbidden, null, []);
        }

        var ownedPharmacies = await _context.Pharmacies
            .AsNoTracking()
            .Where(p => p.OwnerUserId == ownerUserId)
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var selectorList = ownedPharmacies
            .Select(p => new PharmacySelectorItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                District = p.District,
                Governorate = p.Governorate,
                VerificationStatus = p.VerificationStatus
            })
            .ToList();

        if (requestedPharmacyId.HasValue)
        {
            var matched = ownedPharmacies.FirstOrDefault(p => p.Id == requestedPharmacyId.Value);
            if (matched is not null)
            {
                return (PharmacyScopeStatus.Success, matched, selectorList);
            }

            var existsElsewhere = await _context.Pharmacies
                .AsNoTracking()
                .AnyAsync(p => p.Id == requestedPharmacyId.Value, cancellationToken);

            return existsElsewhere
                ? (PharmacyScopeStatus.Forbidden, null, selectorList)
                : (PharmacyScopeStatus.NotFound, null, selectorList);
        }

        if (ownedPharmacies.Count == 0)
        {
            return (PharmacyScopeStatus.NoPharmacyOwned, null, selectorList);
        }

        return (PharmacyScopeStatus.Success, ownedPharmacies[0], selectorList);
    }

    public async Task<ServiceResult<Pharmacy>> RegisterPharmacyAsync(
        string ownerUserId,
        string ownerEmail,
        RegisterPharmacyInputViewModel input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (string.IsNullOrWhiteSpace(ownerUserId))
        {
            return ServiceResult<Pharmacy>.Failure("Authenticated pharmacy owner account is required.");
        }

        var name = input.Name.Trim();
        var licenseNumber = input.LicenseNumber.Trim();
        var city = input.City.Trim();
        var address = input.Address.Trim();
        var phone = input.Phone.Trim();

        if (string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(licenseNumber)
            || string.IsNullOrWhiteSpace(city)
            || string.IsNullOrWhiteSpace(address)
            || string.IsNullOrWhiteSpace(phone))
        {
            return ServiceResult<Pharmacy>.Failure("Please complete all required pharmacy fields.");
        }

        if (input.OpeningTime < TimeSpan.Zero
            || input.OpeningTime >= TimeSpan.FromDays(1)
            || input.ClosingTime < TimeSpan.Zero
            || input.ClosingTime >= TimeSpan.FromDays(1))
        {
            return ServiceResult<Pharmacy>.Failure("Please provide valid opening and closing hours.");
        }

        var (governorate, district, latitude, longitude) = ResolveEgyptLocation(city);

        return await _context.ExecuteRetryableAsync(async ct =>
        {
            var licenseLower = licenseNumber.ToLowerInvariant();
            var licenseExists = await _context.Pharmacies
                .AsNoTracking()
                .AnyAsync(p => p.LicenseNumber.ToLower() == licenseLower, ct);

            if (licenseExists)
            {
                return ServiceResult<Pharmacy>.Failure(
                    $"A pharmacy with license number '{licenseNumber}' is already registered.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(ct);

            var pharmacy = new Pharmacy
            {
                Name = name,
                LicenseNumber = licenseNumber,
                Address = address,
                Governorate = governorate,
                District = district,
                Latitude = latitude,
                Longitude = longitude,
                Phone = phone,
                OpeningTime = input.OpeningTime,
                ClosingTime = input.ClosingTime,
                VerificationStatus = VerificationStatus.PendingReview,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 65.0,
                InventoryAccuracyScore = 65.0,
                ValidInteractionCount = 0,
                CreatedAt = DateTime.UtcNow
            };

            _context.Pharmacies.Add(pharmacy);
            await _context.SaveChangesAsync(ct);

            await _auditService.LogAsync(
                ownerUserId,
                ownerEmail,
                "PharmacySubmitted",
                "Pharmacy",
                pharmacy.Id.ToString(),
                $"Pharmacy '{pharmacy.Name}' (License: {pharmacy.LicenseNumber}, {pharmacy.District}, {pharmacy.Governorate}) submitted for admin verification.");

            await transaction.CommitAsync(ct);
            return ServiceResult<Pharmacy>.Success(pharmacy);
        }, cancellationToken);
    }

    private static (string Governorate, string District, double Latitude, double Longitude) ResolveEgyptLocation(string city)
    {
        var trimmed = city.Trim();
        if (KnownEgyptLocations.TryGetValue(trimmed, out var matched))
        {
            return matched;
        }

        var parts = trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length >= 2)
        {
            var districtPart = TruncateLocation(parts[0]);
            var governoratePart = TruncateLocation(parts[1]);

            if (KnownEgyptLocations.TryGetValue(districtPart, out var byDistrict))
            {
                return (governoratePart, districtPart, byDistrict.Lat, byDistrict.Lng);
            }

            if (KnownEgyptLocations.TryGetValue(governoratePart, out var byGovernorate))
            {
                return (governoratePart, districtPart, byGovernorate.Lat, byGovernorate.Lng);
            }

            return (governoratePart, districtPart, 30.0444, 31.2357);
        }

        var normalized = TruncateLocation(trimmed);
        return (normalized, normalized, 30.0444, 31.2357);
    }

    private static string TruncateLocation(string value) =>
        value.Length <= 100 ? value : value[..100];
}
