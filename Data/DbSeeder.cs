using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Models;
using Tawafar_v1.Services;

namespace Tawafar_v1.Data;

public static class DbSeeder
{
    public static class Roles
    {
        public const string Admin = "Admin";
        public const string PharmacyOwner = "PharmacyOwner";
        public const string User = "User";
    }

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var trustService = serviceProvider.GetRequiredService<ITrustService>();

        await SeedRolesAsync(roleManager);

        var adminUser = await EnsureUserAsync(
            userManager,
            email: "admin@tawafar.eg",
            password: "Admin@123",
            fullName: "Tawafar System Admin",
            governorate: "Cairo",
            district: "Downtown",
            credibilityWeight: 1.0,
            role: Roles.Admin);

        var pharmacyOwner = await EnsureUserAsync(
            userManager,
            email: "pharmacy@tawafar.eg",
            password: "Pharmacy@123",
            fullName: "Dr. Ahmed El-Masry",
            governorate: "Cairo",
            district: "Nasr City",
            credibilityWeight: 1.0,
            role: Roles.PharmacyOwner);

        var demoUser1 = await EnsureUserAsync(
            userManager,
            email: "user@tawafar.eg",
            password: "User@123",
            fullName: "Sara Hassan",
            governorate: "Cairo",
            district: "Maadi",
            credibilityWeight: 1.0,
            role: Roles.User);

        var demoUser2 = await EnsureUserAsync(
            userManager,
            email: "demo.user2@tawafar.eg",
            password: "User@123",
            fullName: "Karim Nabil",
            governorate: "Cairo",
            district: "Nasr City",
            credibilityWeight: 1.0,
            role: Roles.User);

        var demoUser3 = await EnsureUserAsync(
            userManager,
            email: "demo.user3@tawafar.eg",
            password: "User@123",
            fullName: "Mona Adel",
            governorate: "Cairo",
            district: "Heliopolis",
            credibilityWeight: 1.0,
            role: Roles.User);

        var categories = await SeedCategoriesAsync(context);
        var medicines = await SeedMedicinesAsync(context, categories);
        var pharmacies = await SeedPharmaciesAsync(context, pharmacyOwner.Id);
        await EnsureDemo24x7PharmaciesAsync(context, pharmacies);
        await SeedInventoryAsync(context, pharmacies, medicines);
        await SeedHistoricalTrustDataAsync(context, adminUser, pharmacies, medicines, demoUser1, demoUser2, demoUser3);
        await EnsureTwoOfThreeDemoTriggerAsync(context, pharmacies, medicines, demoUser2, demoUser3);

        var allPharmacyIds = await context.Pharmacies.Select(p => p.Id).ToListAsync();
        foreach (var pharmacyId in allPharmacyIds)
        {
            await trustService.RecalculatePharmacyScoresAsync(pharmacyId);
        }

        if (!await context.AuditLogs.AnyAsync(a => a.Action == "SystemSeedCompleted"))
        {
            context.AuditLogs.Add(new AuditLog
            {
                ActorUserId = adminUser.Id,
                ActorEmail = adminUser.Email,
                Action = "SystemSeedCompleted",
                TargetEntity = "Database",
                TargetId = "InitialSeed",
                Details = "Initial categories, medicines, pharmacies, and inventory seeded.",
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        string[] roleNames = [Roles.Admin, Roles.PharmacyOwner, Roles.User];

        foreach (var roleName in roleNames)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to create role '{roleName}': {errors}");
                }
            }
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string governorate,
        string district,
        double credibilityWeight,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                Governorate = governorate,
                District = district,
                CredibilityWeight = credibilityWeight
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create user '{email}': {errors}");
            }
        }
        else if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                var errors = string.Join("; ", updateResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to confirm seeded user '{email}': {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign role '{role}' to '{email}': {errors}");
            }
        }

        return user;
    }

    private static async Task<Dictionary<string, Category>> SeedCategoriesAsync(ApplicationDbContext context)
    {
        var desired = new[]
        {
            new Category { NameEn = "Pain & Fever", NameAr = "مسكنات وخافضات حرارة" },
            new Category { NameEn = "Antibiotics", NameAr = "مضادات حيوية" },
            new Category { NameEn = "Chronic Care", NameAr = "الأمراض المزمنة" },
            new Category { NameEn = "Respiratory & Allergy", NameAr = "الجهاز التنفسي والحساسية" },
            new Category { NameEn = "Digestive & Vitamins", NameAr = "الجهاز الهضمي والفيتامينات" }
        };

        var existing = await context.Categories.ToDictionaryAsync(c => c.NameEn, StringComparer.OrdinalIgnoreCase);

        foreach (var item in desired)
        {
            if (!existing.ContainsKey(item.NameEn))
            {
                context.Categories.Add(item);
                existing[item.NameEn] = item;
            }
        }

        await context.SaveChangesAsync();
        return await context.Categories.ToDictionaryAsync(c => c.NameEn, StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<Dictionary<string, Medicine>> SeedMedicinesAsync(
        ApplicationDbContext context,
        Dictionary<string, Category> categories)
    {
        var desired = new[]
        {
            new Medicine
            {
                NameEn = "Panadol Extra",
                NameAr = "بانادول إكسترا",
                GenericName = "Paracetamol / Caffeine",
                Strength = "500 mg / 65 mg",
                DosageForm = "Tablet",
                PackageSize = "24 Tablets",
                PrescriptionType = PrescriptionType.OTC,
                CategoryId = categories["Pain & Fever"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Cataflam",
                NameAr = "كتافلام",
                GenericName = "Diclofenac Potassium",
                Strength = "50 mg",
                DosageForm = "Tablet",
                PackageSize = "20 Tablets",
                PrescriptionType = PrescriptionType.OTC,
                CategoryId = categories["Pain & Fever"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Tramadol",
                NameAr = "ترامادول",
                GenericName = "Tramadol Hydrochloride",
                Strength = "50 mg",
                DosageForm = "Capsule",
                PackageSize = "10 Capsules",
                PrescriptionType = PrescriptionType.Controlled,
                CategoryId = categories["Pain & Fever"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Augmentin",
                NameAr = "أوجمنتين",
                GenericName = "Amoxicillin / Clavulanic Acid",
                Strength = "1 g",
                DosageForm = "Tablet",
                PackageSize = "14 Tablets",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Antibiotics"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Zithromax",
                NameAr = "زيثروماكس",
                GenericName = "Azithromycin",
                Strength = "500 mg",
                DosageForm = "Tablet",
                PackageSize = "3 Tablets",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Antibiotics"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Hibiotic",
                NameAr = "هايبيوتك",
                GenericName = "Amoxicillin / Clavulanic Acid",
                Strength = "1 g",
                DosageForm = "Tablet",
                PackageSize = "16 Tablets",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Antibiotics"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Concor",
                NameAr = "كونكور",
                GenericName = "Bisoprolol Fumarate",
                Strength = "5 mg",
                DosageForm = "Tablet",
                PackageSize = "30 Tablets",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Chronic Care"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Glucophage",
                NameAr = "جلوكوفاج",
                GenericName = "Metformin Hydrochloride",
                Strength = "1000 mg",
                DosageForm = "Tablet",
                PackageSize = "30 Tablets",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Chronic Care"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Lantus SoloStar",
                NameAr = "لانتوس سولوستار",
                GenericName = "Insulin Glargine",
                Strength = "100 IU/ml",
                DosageForm = "Pre-filled Pen",
                PackageSize = "5 Pens",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Chronic Care"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Lyrica",
                NameAr = "ليريكا",
                GenericName = "Pregabalin",
                Strength = "75 mg",
                DosageForm = "Capsule",
                PackageSize = "14 Capsules",
                PrescriptionType = PrescriptionType.Controlled,
                CategoryId = categories["Chronic Care"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Congestal",
                NameAr = "كونجستال",
                GenericName = "Paracetamol / Chlorpheniramine / Pseudoephedrine",
                Strength = "650 mg / 4 mg / 60 mg",
                DosageForm = "Tablet",
                PackageSize = "20 Tablets",
                PrescriptionType = PrescriptionType.OTC,
                CategoryId = categories["Respiratory & Allergy"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Ventolin Evohaler",
                NameAr = "فنتولين إيفوهيلر",
                GenericName = "Salbutamol",
                Strength = "100 mcg/dose",
                DosageForm = "Inhaler",
                PackageSize = "200 Doses",
                PrescriptionType = PrescriptionType.PrescriptionOnly,
                CategoryId = categories["Respiratory & Allergy"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Telfast",
                NameAr = "تلفاست",
                GenericName = "Fexofenadine Hydrochloride",
                Strength = "180 mg",
                DosageForm = "Tablet",
                PackageSize = "20 Tablets",
                PrescriptionType = PrescriptionType.OTC,
                CategoryId = categories["Respiratory & Allergy"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Antinal",
                NameAr = "أنتينال",
                GenericName = "Nifuroxazide",
                Strength = "200 mg",
                DosageForm = "Capsule",
                PackageSize = "24 Capsules",
                PrescriptionType = PrescriptionType.OTC,
                CategoryId = categories["Digestive & Vitamins"].Id,
                IsActive = true
            },
            new Medicine
            {
                NameEn = "Controloc",
                NameAr = "كونترولوك",
                GenericName = "Pantoprazole",
                Strength = "40 mg",
                DosageForm = "Tablet",
                PackageSize = "14 Tablets",
                PrescriptionType = PrescriptionType.OTC,
                CategoryId = categories["Digestive & Vitamins"].Id,
                IsActive = true
            }
        };

        var existing = await context.Medicines.ToDictionaryAsync(m => m.NameEn, StringComparer.OrdinalIgnoreCase);

        foreach (var item in desired)
        {
            if (!existing.ContainsKey(item.NameEn))
            {
                context.Medicines.Add(item);
                existing[item.NameEn] = item;
            }
        }

        await context.SaveChangesAsync();
        return await context.Medicines.ToDictionaryAsync(m => m.NameEn, StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<Dictionary<string, Pharmacy>> SeedPharmaciesAsync(
        ApplicationDbContext context,
        string ownerUserId)
    {
        var now = DateTime.UtcNow;

        var desired = new[]
        {
            new Pharmacy
            {
                Name = "El-Masry Care Pharmacy",
                Address = "14 Abbas El-Akkad St, Nasr City",
                Governorate = "Cairo",
                District = "Nasr City",
                Latitude = 30.0561,
                Longitude = 31.3301,
                Phone = "0222741100",
                OpeningTime = new TimeSpan(0, 0, 0),
                ClosingTime = new TimeSpan(23, 59, 0),
                LicenseNumber = "EGY-CAI-1001",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 65.0,
                InventoryAccuracyScore = 65.0,
                ValidInteractionCount = 0,
                CreatedAt = now.AddDays(-90)
            },
            new Pharmacy
            {
                Name = "Maadi Nile Pharmacy",
                Address = "22 Road 9, Maadi",
                Governorate = "Cairo",
                District = "Maadi",
                Latitude = 29.9602,
                Longitude = 31.2569,
                Phone = "0223582200",
                OpeningTime = new TimeSpan(0, 0, 0),
                ClosingTime = new TimeSpan(23, 59, 0),
                LicenseNumber = "EGY-CAI-1002",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 65.0,
                InventoryAccuracyScore = 65.0,
                ValidInteractionCount = 0,
                CreatedAt = now.AddDays(-65)
            },
            new Pharmacy
            {
                Name = "Heliopolis Central Pharmacy",
                Address = "45 Al-Merghany St, Heliopolis",
                Governorate = "Cairo",
                District = "Heliopolis",
                Latitude = 30.0875,
                Longitude = 31.3292,
                Phone = "0224153300",
                OpeningTime = new TimeSpan(8, 30, 0),
                ClosingTime = new TimeSpan(23, 30, 0),
                LicenseNumber = "EGY-CAI-1003",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 76.8,
                InventoryAccuracyScore = 79.0,
                ValidInteractionCount = 19,
                CreatedAt = now.AddDays(-45)
            },
            new Pharmacy
            {
                Name = "Shubra El-Kheima Al-Shifa Pharmacy",
                Address = "18 Ahmed Orabi St, Shubra El-Kheima",
                Governorate = "Qalyubia",
                District = "Shubra El-Kheima",
                Latitude = 30.1286,
                Longitude = 31.2422,
                Phone = "0244704400",
                OpeningTime = new TimeSpan(9, 0, 0),
                ClosingTime = new TimeSpan(23, 0, 0),
                LicenseNumber = "EGY-QLY-2001",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 65.0,
                InventoryAccuracyScore = 65.0,
                ValidInteractionCount = 6,
                CreatedAt = now.AddDays(-14)
            },
            new Pharmacy
            {
                Name = "Banha University Pharmacy",
                Address = "10 Farid Nada St, Banha",
                Governorate = "Qalyubia",
                District = "Banha",
                Latitude = 30.4660,
                Longitude = 31.1848,
                Phone = "0133225500",
                OpeningTime = new TimeSpan(9, 0, 0),
                ClosingTime = new TimeSpan(22, 30, 0),
                LicenseNumber = "EGY-QLY-2002",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 54.5,
                InventoryAccuracyScore = 58.0,
                ValidInteractionCount = 15,
                CreatedAt = now.AddDays(-40)
            },
            new Pharmacy
            {
                Name = "Qalyub Al-Amal Pharmacy",
                Address = "7 El-Mahatta St, Qalyub",
                Governorate = "Qalyubia",
                District = "Qalyub",
                Latitude = 30.1792,
                Longitude = 31.2063,
                Phone = "0242156600",
                OpeningTime = new TimeSpan(9, 0, 0),
                ClosingTime = new TimeSpan(23, 0, 0),
                LicenseNumber = "EGY-QLY-2003",
                VerificationStatus = VerificationStatus.PendingReview,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 65.0,
                InventoryAccuracyScore = 65.0,
                ValidInteractionCount = 0,
                CreatedAt = now.AddDays(-2)
            }
        };

        var existing = await context.Pharmacies.ToDictionaryAsync(p => p.LicenseNumber, StringComparer.OrdinalIgnoreCase);

        foreach (var item in desired)
        {
            if (!existing.ContainsKey(item.LicenseNumber))
            {
                context.Pharmacies.Add(item);
                existing[item.LicenseNumber] = item;
            }
        }

        await context.SaveChangesAsync();
        return await context.Pharmacies.ToDictionaryAsync(p => p.LicenseNumber, StringComparer.OrdinalIgnoreCase);
    }

    private static async Task SeedInventoryAsync(
        ApplicationDbContext context,
        Dictionary<string, Pharmacy> pharmacies,
        Dictionary<string, Medicine> medicines)
    {
        var now = DateTime.UtcNow;

        var specs = new (string License, string MedicineName, int Qty, AvailabilityStatus Status, int HoursAgo, string? UnknownReason)[]
        {
            // El-Masry Care Pharmacy (Cairo - Nasr City, high reliability, fresh updates)
            ("EGY-CAI-1001", "Panadol Extra", 32, AvailabilityStatus.Available, 0, null),
            ("EGY-CAI-1001", "Augmentin", 18, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1001", "Concor", 14, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1001", "Lantus SoloStar", 3, AvailabilityStatus.LowStock, 2, null),
            ("EGY-CAI-1001", "Tramadol", 6, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1001", "Ventolin Evohaler", 0, AvailabilityStatus.OutOfStock, 2, null),
            ("EGY-CAI-1001", "Controloc", 20, AvailabilityStatus.Available, 0, null),

            // Maadi Nile Pharmacy (Cairo - Maadi)
            ("EGY-CAI-1002", "Panadol Extra", 25, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1002", "Cataflam", 4, AvailabilityStatus.LowStock, 3, null),
            ("EGY-CAI-1002", "Glucophage", 22, AvailabilityStatus.Available, 2, null),
            ("EGY-CAI-1002", "Lantus SoloStar", 9, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1002", "Zithromax", 0, AvailabilityStatus.OutOfStock, 4, null),
            ("EGY-CAI-1002", "Antinal", 15, AvailabilityStatus.Available, 30, null), // Stale (>24h)
            ("EGY-CAI-1002", "Lyrica", 4, AvailabilityStatus.LowStock, 2, null),

            // Heliopolis Central Pharmacy (Cairo - Heliopolis)
            ("EGY-CAI-1003", "Augmentin", 2, AvailabilityStatus.LowStock, 2, null),
            ("EGY-CAI-1003", "Hibiotic", 19, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1003", "Congestal", 28, AvailabilityStatus.Available, 2, null),
            ("EGY-CAI-1003", "Telfast", 11, AvailabilityStatus.Available, 28, null), // Stale (>24h)
            ("EGY-CAI-1003", "Ventolin Evohaler", 7, AvailabilityStatus.Available, 1, null),
            ("EGY-CAI-1003", "Concor", 10, AvailabilityStatus.Unknown, 60, "Inventory not updated for over 48 hours"), // Unknown (>48h)

            // Shubra El-Kheima Al-Shifa Pharmacy (Qalyubia - new pharmacy)
            ("EGY-QLY-2001", "Panadol Extra", 16, AvailabilityStatus.Available, 1, null),
            ("EGY-QLY-2001", "Congestal", 3, AvailabilityStatus.LowStock, 3, null),
            ("EGY-QLY-2001", "Zithromax", 12, AvailabilityStatus.Available, 2, null),
            ("EGY-QLY-2001", "Glucophage", 0, AvailabilityStatus.OutOfStock, 5, null),
            ("EGY-QLY-2001", "Controloc", 9, AvailabilityStatus.Available, 32, null), // Stale (>24h)

            // Banha University Pharmacy (Qalyubia - Banha, lower reliability with stale/unknown mix)
            ("EGY-QLY-2002", "Cataflam", 14, AvailabilityStatus.Available, 2, null),
            ("EGY-QLY-2002", "Hibiotic", 3, AvailabilityStatus.LowStock, 4, null),
            ("EGY-QLY-2002", "Antinal", 24, AvailabilityStatus.Available, 1, null),
            ("EGY-QLY-2002", "Telfast", 0, AvailabilityStatus.OutOfStock, 3, null),
            ("EGY-QLY-2002", "Lantus SoloStar", 6, AvailabilityStatus.Unknown, 72, "Inventory not updated for over 48 hours"), // Unknown (>48h)

            // Qalyub Al-Amal Pharmacy (Qalyubia - PendingReview, hidden from public search)
            ("EGY-QLY-2003", "Panadol Extra", 18, AvailabilityStatus.Available, 1, null),
            ("EGY-QLY-2003", "Augmentin", 10, AvailabilityStatus.Available, 2, null),
            ("EGY-QLY-2003", "Concor", 4, AvailabilityStatus.LowStock, 2, null)
        };

        var existingKeys = await context.InventoryRecords
            .Select(i => new { i.PharmacyId, i.MedicineId })
            .ToListAsync();

        var keySet = existingKeys
            .Select(k => (k.PharmacyId, k.MedicineId))
            .ToHashSet();

        foreach (var spec in specs)
        {
            var pharmacy = pharmacies[spec.License];
            var medicine = medicines[spec.MedicineName];

            if (!keySet.Add((pharmacy.Id, medicine.Id)))
            {
                continue;
            }

            var updatedAt = spec.HoursAgo == 0
                ? now.AddMinutes(-25)
                : now.AddHours(-spec.HoursAgo);

            context.InventoryRecords.Add(new InventoryRecord
            {
                PharmacyId = pharmacy.Id,
                MedicineId = medicine.Id,
                Quantity = spec.Qty,
                LowStockThreshold = 5,
                Status = spec.Status,
                UnknownReason = spec.UnknownReason,
                LastUpdated = updatedAt,
                LastVerified = spec.Status == AvailabilityStatus.Unknown ? null : updatedAt,
                IsUnderReview = false
            });
        }

        await context.SaveChangesAsync();
    }

    private static async Task EnsureDemo24x7PharmaciesAsync(
        ApplicationDbContext context,
        Dictionary<string, Pharmacy> pharmacies)
    {
        var open24HoursStart = TimeSpan.Zero;
        var open24HoursEnd = new TimeSpan(23, 59, 0);
        string[] alwaysOpenLicenses = ["EGY-CAI-1001", "EGY-CAI-1002"];

        var changed = false;
        foreach (var license in alwaysOpenLicenses)
        {
            if (pharmacies.TryGetValue(license, out var pharmacy)
                && (pharmacy.OpeningTime != open24HoursStart || pharmacy.ClosingTime != open24HoursEnd))
            {
                pharmacy.OpeningTime = open24HoursStart;
                pharmacy.ClosingTime = open24HoursEnd;
                changed = true;
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedHistoricalTrustDataAsync(
        ApplicationDbContext context,
        ApplicationUser adminUser,
        Dictionary<string, Pharmacy> pharmacies,
        Dictionary<string, Medicine> medicines,
        ApplicationUser demoUser1,
        ApplicationUser demoUser2,
        ApplicationUser demoUser3)
    {
        var now = DateTime.UtcNow;

        var seededLicenses = await context.AuditLogs
            .AsNoTracking()
            .Where(a => a.Action == "HistoricalTrustDataSeeded" && a.TargetEntity == "Pharmacy")
            .Select(a => a.TargetId)
            .ToListAsync();

        var seededSet = seededLicenses.ToHashSet(StringComparer.OrdinalIgnoreCase);

        void AddConfirmation(
            Pharmacy pharmacy,
            string medicineName,
            ApplicationUser user,
            ConfirmationResult result,
            int daysAgo)
        {
            context.AvailabilityConfirmations.Add(new AvailabilityConfirmation
            {
                UserId = user.Id,
                PharmacyId = pharmacy.Id,
                MedicineId = medicines[medicineName].Id,
                Result = result,
                CredibilityWeight = user.CredibilityWeight > 0.0 ? user.CredibilityWeight : 1.0,
                CreatedAt = now.AddDays(-daysAgo)
            });
        }

        void AddReservation(
            Pharmacy pharmacy,
            string medicineName,
            ApplicationUser user,
            int quantity,
            ReservationStatus status,
            string? pickupCode,
            string? cancelReason,
            int daysAgo)
        {
            var createdAt = now.AddDays(-daysAgo);
            context.Reservations.Add(new Reservation
            {
                UserId = user.Id,
                PharmacyId = pharmacy.Id,
                MedicineId = medicines[medicineName].Id,
                Quantity = quantity,
                Status = status,
                PickupCode = pickupCode,
                CancelReason = cancelReason,
                CreatedAt = createdAt,
                ExpiresAt = createdAt.AddHours(2)
            });
        }

        void MarkSeeded(Pharmacy pharmacy, string summary)
        {
            context.AuditLogs.Add(new AuditLog
            {
                ActorUserId = adminUser.Id,
                ActorEmail = adminUser.Email,
                Action = "HistoricalTrustDataSeeded",
                TargetEntity = "Pharmacy",
                TargetId = pharmacy.LicenseNumber,
                Details = summary,
                CreatedAt = now
            });
        }

        // 1. El-Masry Care Pharmacy (EGY-CAI-1001): 10 Available confirmations (3-11d ago, never on Augmentin) + 5 Fulfilled reservations.
        //    Combined with the 2 recent OutOfStock confirmations on Augmentin => 17 interactions.
        if (pharmacies.TryGetValue("EGY-CAI-1001", out var elMasry) && !seededSet.Contains(elMasry.LicenseNumber))
        {
            AddConfirmation(elMasry, "Panadol Extra", demoUser1, ConfirmationResult.Available, 3);
            AddConfirmation(elMasry, "Panadol Extra", demoUser2, ConfirmationResult.Available, 5);
            AddConfirmation(elMasry, "Panadol Extra", demoUser3, ConfirmationResult.Available, 8);
            AddConfirmation(elMasry, "Concor", demoUser1, ConfirmationResult.Available, 4);
            AddConfirmation(elMasry, "Concor", demoUser2, ConfirmationResult.Available, 7);
            AddConfirmation(elMasry, "Concor", demoUser3, ConfirmationResult.Available, 10);
            AddConfirmation(elMasry, "Controloc", demoUser1, ConfirmationResult.Available, 6);
            AddConfirmation(elMasry, "Controloc", demoUser2, ConfirmationResult.Available, 9);
            AddConfirmation(elMasry, "Controloc", demoUser3, ConfirmationResult.Available, 11);
            AddConfirmation(elMasry, "Lantus SoloStar", demoUser2, ConfirmationResult.Available, 4);

            AddReservation(elMasry, "Panadol Extra", demoUser1, 1, ReservationStatus.Fulfilled, "4101", null, 5);
            AddReservation(elMasry, "Concor", demoUser2, 2, ReservationStatus.Fulfilled, "4102", null, 7);
            AddReservation(elMasry, "Controloc", demoUser3, 1, ReservationStatus.Fulfilled, "4103", null, 9);
            AddReservation(elMasry, "Panadol Extra", demoUser2, 2, ReservationStatus.Fulfilled, "4104", null, 11);
            AddReservation(elMasry, "Lantus SoloStar", demoUser3, 1, ReservationStatus.Fulfilled, "4105", null, 12);

            MarkSeeded(elMasry, "Seeded 10 historical confirmations and 5 fulfilled reservations for El-Masry Care Pharmacy.");
        }

        // 2. Maadi Nile Pharmacy (EGY-CAI-1002): 8 confirmations (7 Available, 1 OutOfStock) + 4 reservations (3 Fulfilled, 1 Expired) => 12 interactions.
        if (pharmacies.TryGetValue("EGY-CAI-1002", out var maadi) && !seededSet.Contains(maadi.LicenseNumber))
        {
            AddConfirmation(maadi, "Panadol Extra", demoUser1, ConfirmationResult.Available, 3);
            AddConfirmation(maadi, "Panadol Extra", demoUser2, ConfirmationResult.Available, 6);
            AddConfirmation(maadi, "Glucophage", demoUser2, ConfirmationResult.Available, 4);
            AddConfirmation(maadi, "Glucophage", demoUser3, ConfirmationResult.Available, 8);
            AddConfirmation(maadi, "Lantus SoloStar", demoUser1, ConfirmationResult.Available, 5);
            AddConfirmation(maadi, "Lantus SoloStar", demoUser3, ConfirmationResult.Available, 9);
            AddConfirmation(maadi, "Cataflam", demoUser2, ConfirmationResult.Available, 7);
            AddConfirmation(maadi, "Zithromax", demoUser3, ConfirmationResult.OutOfStock, 10);

            AddReservation(maadi, "Panadol Extra", demoUser2, 1, ReservationStatus.Fulfilled, "5201", null, 4);
            AddReservation(maadi, "Glucophage", demoUser3, 2, ReservationStatus.Fulfilled, "5202", null, 6);
            AddReservation(maadi, "Lantus SoloStar", demoUser2, 1, ReservationStatus.Fulfilled, "5203", null, 9);
            AddReservation(maadi, "Cataflam", demoUser3, 1, ReservationStatus.Expired, null, null, 11);

            MarkSeeded(maadi, "Seeded 8 historical confirmations and 4 reservations for Maadi Nile Pharmacy.");
        }

        // 3. Heliopolis Central Pharmacy (EGY-CAI-1003): 7 confirmations (5 Available, 2 OutOfStock on distinct items) + 4 reservations (3 Fulfilled, 1 CancelledByPharmacy) => 11 interactions.
        if (pharmacies.TryGetValue("EGY-CAI-1003", out var heliopolis) && !seededSet.Contains(heliopolis.LicenseNumber))
        {
            AddConfirmation(heliopolis, "Hibiotic", demoUser1, ConfirmationResult.Available, 4);
            AddConfirmation(heliopolis, "Hibiotic", demoUser2, ConfirmationResult.Available, 8);
            AddConfirmation(heliopolis, "Congestal", demoUser2, ConfirmationResult.Available, 5);
            AddConfirmation(heliopolis, "Congestal", demoUser3, ConfirmationResult.Available, 9);
            AddConfirmation(heliopolis, "Ventolin Evohaler", demoUser1, ConfirmationResult.Available, 6);
            AddConfirmation(heliopolis, "Augmentin", demoUser3, ConfirmationResult.OutOfStock, 7);
            AddConfirmation(heliopolis, "Telfast", demoUser2, ConfirmationResult.OutOfStock, 11);

            AddReservation(heliopolis, "Hibiotic", demoUser2, 1, ReservationStatus.Fulfilled, "6301", null, 4);
            AddReservation(heliopolis, "Congestal", demoUser3, 2, ReservationStatus.Fulfilled, "6302", null, 7);
            AddReservation(heliopolis, "Ventolin Evohaler", demoUser2, 1, ReservationStatus.Fulfilled, "6303", null, 10);
            AddReservation(heliopolis, "Augmentin", demoUser3, 1, ReservationStatus.CancelledByPharmacy, null, "Stock adjustment after inventory audit", 12);

            MarkSeeded(heliopolis, "Seeded 7 historical confirmations and 4 reservations for Heliopolis Central Pharmacy.");
        }

        // 4. Shubra El-Kheima Al-Shifa Pharmacy (EGY-QLY-2001): 4 confirmations + 2 Fulfilled reservations => 6 interactions (< 10 New Pharmacy baseline).
        if (pharmacies.TryGetValue("EGY-QLY-2001", out var shubra) && !seededSet.Contains(shubra.LicenseNumber))
        {
            AddConfirmation(shubra, "Panadol Extra", demoUser2, ConfirmationResult.Available, 4);
            AddConfirmation(shubra, "Panadol Extra", demoUser3, ConfirmationResult.Available, 7);
            AddConfirmation(shubra, "Zithromax", demoUser2, ConfirmationResult.Available, 5);
            AddConfirmation(shubra, "Zithromax", demoUser3, ConfirmationResult.Available, 9);

            AddReservation(shubra, "Panadol Extra", demoUser2, 1, ReservationStatus.Fulfilled, "7401", null, 5);
            AddReservation(shubra, "Zithromax", demoUser3, 1, ReservationStatus.Fulfilled, "7402", null, 8);

            MarkSeeded(shubra, "Seeded 4 historical confirmations and 2 fulfilled reservations for Shubra El-Kheima Al-Shifa Pharmacy.");
        }

        // 5. Banha University Pharmacy (EGY-QLY-2002): 7 confirmations (3 Available, 4 OutOfStock across distinct medicines/days) + 5 reservations (2 Fulfilled, 2 CancelledByPharmacy, 1 Expired) => 12 interactions (< 60% reliability).
        if (pharmacies.TryGetValue("EGY-QLY-2002", out var banha) && !seededSet.Contains(banha.LicenseNumber))
        {
            AddConfirmation(banha, "Antinal", demoUser2, ConfirmationResult.Available, 4);
            AddConfirmation(banha, "Antinal", demoUser3, ConfirmationResult.Available, 7);
            AddConfirmation(banha, "Cataflam", demoUser2, ConfirmationResult.Available, 5);
            AddConfirmation(banha, "Hibiotic", demoUser2, ConfirmationResult.OutOfStock, 6);
            AddConfirmation(banha, "Telfast", demoUser3, ConfirmationResult.OutOfStock, 8);
            AddConfirmation(banha, "Cataflam", demoUser3, ConfirmationResult.OutOfStock, 10);
            AddConfirmation(banha, "Lantus SoloStar", demoUser2, ConfirmationResult.OutOfStock, 11);

            AddReservation(banha, "Antinal", demoUser2, 2, ReservationStatus.Fulfilled, "8501", null, 4);
            AddReservation(banha, "Cataflam", demoUser3, 1, ReservationStatus.Fulfilled, "8502", null, 6);
            AddReservation(banha, "Hibiotic", demoUser2, 1, ReservationStatus.CancelledByPharmacy, null, "Supplier restock delay", 8);
            AddReservation(banha, "Cataflam", demoUser3, 2, ReservationStatus.CancelledByPharmacy, null, "Shelf stock discrepancy", 10);
            AddReservation(banha, "Antinal", demoUser2, 1, ReservationStatus.Expired, null, null, 12);

            MarkSeeded(banha, "Seeded 7 historical confirmations and 5 reservations for Banha University Pharmacy.");
        }

        await context.SaveChangesAsync();
    }

    private static async Task EnsureTwoOfThreeDemoTriggerAsync(
        ApplicationDbContext context,
        Dictionary<string, Pharmacy> pharmacies,
        Dictionary<string, Medicine> medicines,
        ApplicationUser demoUser2,
        ApplicationUser demoUser3)
    {
        if (!pharmacies.TryGetValue("EGY-CAI-1001", out var elMasry)
            || !medicines.TryGetValue("Augmentin", out var augmentin))
        {
            return;
        }

        var inventoryRecord = await context.InventoryRecords
            .FirstOrDefaultAsync(i => i.PharmacyId == elMasry.Id && i.MedicineId == augmentin.Id);

        if (inventoryRecord is null || inventoryRecord.IsUnderReview)
        {
            return;
        }

        var now = DateTime.UtcNow;

        // Keep the demo trigger item fresh and Available on startup if it aged past 24h while still stocked.
        var latestTimestamp = inventoryRecord.LastVerified.HasValue && inventoryRecord.LastVerified.Value > inventoryRecord.LastUpdated
            ? inventoryRecord.LastVerified.Value
            : inventoryRecord.LastUpdated;

        if (inventoryRecord.Quantity > inventoryRecord.LowStockThreshold
            && (now - latestTimestamp) > TimeSpan.FromHours(24))
        {
            inventoryRecord.LastVerified = now.AddMinutes(-20);
            inventoryRecord.Status = AvailabilityStatus.Available;
            inventoryRecord.UnknownReason = null;
        }

        await EnsureRecentOutOfStockConfirmationAsync(context, demoUser2, elMasry.Id, augmentin.Id, now.AddMinutes(-50), now);
        await EnsureRecentOutOfStockConfirmationAsync(context, demoUser3, elMasry.Id, augmentin.Id, now.AddMinutes(-35), now);

        var hasActiveIncident = await context.InconsistencyIncidents
            .AnyAsync(i => i.PharmacyId == elMasry.Id
                        && i.MedicineId == augmentin.Id
                        && (i.State == IncidentState.Open || i.State == IncidentState.Escalated));

        if (!hasActiveIncident)
        {
            context.InconsistencyIncidents.Add(new InconsistencyIncident
            {
                PharmacyId = elMasry.Id,
                MedicineId = augmentin.Id,
                Level = 1,
                State = IncidentState.Open,
                ReportCount = 2,
                CreatedAt = now.AddMinutes(-35)
            });
        }

        await context.SaveChangesAsync();
    }

    private static async Task EnsureRecentOutOfStockConfirmationAsync(
        ApplicationDbContext context,
        ApplicationUser user,
        int pharmacyId,
        int medicineId,
        DateTime targetCreatedAt,
        DateTime now)
    {
        var existing = await context.AvailabilityConfirmations
            .Where(c => c.UserId == user.Id
                     && c.PharmacyId == pharmacyId
                     && c.MedicineId == medicineId
                     && c.Result == ConfirmationResult.OutOfStock)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync();

        if (existing is null)
        {
            context.AvailabilityConfirmations.Add(new AvailabilityConfirmation
            {
                UserId = user.Id,
                PharmacyId = pharmacyId,
                MedicineId = medicineId,
                Result = ConfirmationResult.OutOfStock,
                CredibilityWeight = user.CredibilityWeight > 0.0 ? user.CredibilityWeight : 1.0,
                CreatedAt = targetCreatedAt
            });
            return;
        }

        if (existing.CreatedAt < now.AddHours(-4))
        {
            existing.CreatedAt = targetCreatedAt;
        }
    }
}
