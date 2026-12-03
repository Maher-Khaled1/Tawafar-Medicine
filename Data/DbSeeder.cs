using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Models;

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

        await EnsureUserAsync(
            userManager,
            email: "user@tawafar.eg",
            password: "User@123",
            fullName: "Sara Hassan",
            governorate: "Cairo",
            district: "Maadi",
            credibilityWeight: 1.0,
            role: Roles.User);

        var categories = await SeedCategoriesAsync(context);
        var medicines = await SeedMedicinesAsync(context, categories);
        var pharmacies = await SeedPharmaciesAsync(context, pharmacyOwner.Id);
        await SeedInventoryAsync(context, pharmacies, medicines);

        if (!await context.AuditLogs.AnyAsync())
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
                OpeningTime = new TimeSpan(9, 0, 0),
                ClosingTime = new TimeSpan(23, 59, 0),
                LicenseNumber = "EGY-CAI-1001",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 93.4,
                InventoryAccuracyScore = 95.0,
                ValidInteractionCount = 48,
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
                OpeningTime = new TimeSpan(8, 0, 0),
                ClosingTime = new TimeSpan(23, 0, 0),
                LicenseNumber = "EGY-CAI-1002",
                VerificationStatus = VerificationStatus.Verified,
                OwnerUserId = ownerUserId,
                ReliabilityScore = 85.2,
                InventoryAccuracyScore = 88.0,
                ValidInteractionCount = 31,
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
}
