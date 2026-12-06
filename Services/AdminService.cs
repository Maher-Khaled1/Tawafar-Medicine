using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

/// <summary>
/// Implements Admin Panel operations with full audit logging and non-destructive catalog management.
/// </summary>
public sealed class AdminService(
    ApplicationDbContext context,
    IAuditService auditService,
    IInventoryService inventoryService) : IAdminService
{
    private const double LowReliabilityThreshold = 60.0;

    private readonly ApplicationDbContext _context = context;
    private readonly IAuditService _auditService = auditService;
    private readonly IInventoryService _inventoryService = inventoryService;

    public async Task<AdminOverviewViewModel> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var header = await BuildHeaderAsync("Overview", cancellationToken);

        var candidatePharmacies = await _context.Pharmacies
            .AsNoTracking()
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.LicenseNumber,
                p.Governorate,
                p.District,
                p.VerificationStatus,
                p.ReliabilityScore,
                OpenIncidentsCount = p.InconsistencyIncidents
                    .Count(i => i.State == IncidentState.Open || i.State == IncidentState.Escalated),
                UnderReviewItemsCount = p.InventoryRecords.Count(ir => ir.IsUnderReview)
            })
            .Where(p =>
                (p.VerificationStatus == VerificationStatus.Verified && p.ReliabilityScore < LowReliabilityThreshold)
                || p.OpenIncidentsCount > 0
                || p.UnderReviewItemsCount > 0
                || p.VerificationStatus == VerificationStatus.PendingReview)
            .ToListAsync(cancellationToken);

        var needsReview = candidatePharmacies
            .OrderByDescending(p => p.OpenIncidentsCount)
            .ThenByDescending(p => p.UnderReviewItemsCount)
            .ThenBy(p => p.ReliabilityScore)
            .Select(p =>
            {
                var reasons = new List<string>();
                if (p.VerificationStatus == VerificationStatus.PendingReview)
                {
                    reasons.Add("Pending Verification");
                }
                if (p.VerificationStatus == VerificationStatus.Verified && p.ReliabilityScore < LowReliabilityThreshold)
                {
                    reasons.Add($"Reliability < 60% ({p.ReliabilityScore:0.0}%)");
                }
                if (p.OpenIncidentsCount > 0)
                {
                    reasons.Add($"{p.OpenIncidentsCount} Active Incident(s)");
                }
                if (p.UnderReviewItemsCount > 0)
                {
                    reasons.Add($"{p.UnderReviewItemsCount} Item(s) Under Review");
                }

                return new AdminNeedsReviewPharmacyViewModel
                {
                    PharmacyId = p.Id,
                    Name = p.Name,
                    LicenseNumber = p.LicenseNumber,
                    Governorate = p.Governorate,
                    District = p.District,
                    VerificationStatus = p.VerificationStatus,
                    ReliabilityScore = p.ReliabilityScore,
                    OpenIncidentsCount = p.OpenIncidentsCount,
                    UnderReviewItemsCount = p.UnderReviewItemsCount,
                    Reasons = reasons
                };
            })
            .ToList();

        return new AdminOverviewViewModel
        {
            Header = header,
            NeedsReviewPharmacies = needsReview
        };
    }

    public async Task<AdminPharmaciesViewModel> GetPharmaciesAsync(
        VerificationStatus? statusFilter,
        CancellationToken cancellationToken = default)
    {
        var header = await BuildHeaderAsync("Pharmacies", cancellationToken);

        var allCounts = await _context.Pharmacies
            .AsNoTracking()
            .GroupBy(p => p.VerificationStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var query = _context.Pharmacies
            .AsNoTracking()
            .AsQueryable();

        if (statusFilter.HasValue)
        {
            query = query.Where(p => p.VerificationStatus == statusFilter.Value);
        }

        var rows = await query
            .OrderBy(p => p.VerificationStatus == VerificationStatus.PendingReview ? 0 : 1)
            .ThenBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.LicenseNumber,
                p.Address,
                p.Governorate,
                p.District,
                p.Phone,
                OwnerName = p.OwnerUser.FullName,
                OwnerEmail = p.OwnerUser.Email ?? string.Empty,
                p.VerificationStatus,
                p.ReliabilityScore,
                p.InventoryAccuracyScore,
                p.ValidInteractionCount,
                p.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(p => new AdminPharmacyItemViewModel
        {
            Id = p.Id,
            Name = p.Name,
            LicenseNumber = p.LicenseNumber,
            Address = p.Address,
            Governorate = p.Governorate,
            District = p.District,
            Phone = p.Phone,
            OwnerName = p.OwnerName,
            OwnerEmail = p.OwnerEmail,
            VerificationStatus = p.VerificationStatus,
            ReliabilityScore = p.ReliabilityScore,
            InventoryAccuracyScore = p.InventoryAccuracyScore,
            ValidInteractionCount = p.ValidInteractionCount,
            CreatedAtLocal = EgyptTimeHelper.UtcToEgyptLocal(p.CreatedAt)
        }).ToList();

        return new AdminPharmaciesViewModel
        {
            Header = header,
            SelectedStatus = statusFilter,
            Pharmacies = items,
            TotalCount = allCounts.Sum(x => x.Count),
            PendingCount = allCounts.FirstOrDefault(x => x.Status == VerificationStatus.PendingReview)?.Count ?? 0,
            VerifiedCount = allCounts.FirstOrDefault(x => x.Status == VerificationStatus.Verified)?.Count ?? 0,
            RejectedCount = allCounts.FirstOrDefault(x => x.Status == VerificationStatus.Rejected)?.Count ?? 0,
            SuspendedCount = allCounts.FirstOrDefault(x => x.Status == VerificationStatus.Suspended)?.Count ?? 0
        };
    }

    public async Task<ServiceResult<Pharmacy>> UpdatePharmacyStatusAsync(
        int pharmacyId,
        VerificationStatus targetStatus,
        string reason,
        string actorUserId,
        string actorEmail)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult<Pharmacy>.Failure("A reason note is required for pharmacy status changes.");
        }

        if (targetStatus != VerificationStatus.Verified
            && targetStatus != VerificationStatus.Rejected
            && targetStatus != VerificationStatus.Suspended)
        {
            return ServiceResult<Pharmacy>.Failure("Invalid target verification status.");
        }

        var trimmedReason = reason.Trim();

        return await _context.ExecuteRetryableAsync(async () =>
        {
            var pharmacy = await _context.Pharmacies.FirstOrDefaultAsync(p => p.Id == pharmacyId);
            if (pharmacy is null)
            {
                return ServiceResult<Pharmacy>.Failure("Pharmacy not found.");
            }

            if (pharmacy.VerificationStatus == targetStatus)
            {
                return ServiceResult<Pharmacy>.Failure($"Pharmacy is already {targetStatus}.");
            }

            var oldStatus = pharmacy.VerificationStatus;

            await using var transaction = await _context.Database.BeginTransactionAsync();

            pharmacy.VerificationStatus = targetStatus;
            await _context.SaveChangesAsync();

            var actionName = (oldStatus, targetStatus) switch
            {
                (_, VerificationStatus.Rejected) => "PharmacyRejected",
                (_, VerificationStatus.Suspended) => "PharmacySuspended",
                (VerificationStatus.Rejected, VerificationStatus.Verified) => "PharmacyReactivated",
                (VerificationStatus.Suspended, VerificationStatus.Verified) => "PharmacyReactivated",
                _ => "PharmacyApproved"
            };

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                actionName,
                "Pharmacy",
                pharmacy.Id.ToString(),
                $"Pharmacy '{pharmacy.Name}' ({pharmacy.LicenseNumber}) changed from {oldStatus} to {targetStatus}. Reason: {trimmedReason}");

            await transaction.CommitAsync();
            return ServiceResult<Pharmacy>.Success(pharmacy);
        });
    }

    public async Task<AdminIncidentsViewModel> GetIncidentsAsync(
        IncidentState? stateFilter,
        CancellationToken cancellationToken = default)
    {
        var header = await BuildHeaderAsync("Incidents", cancellationToken);

        var query = _context.InconsistencyIncidents
            .AsNoTracking()
            .AsQueryable();

        if (stateFilter.HasValue)
        {
            query = query.Where(i => i.State == stateFilter.Value);
        }

        var incidents = await query
            .OrderBy(i => i.State == IncidentState.Escalated ? 0 : i.State == IncidentState.Open ? 1 : 2)
            .ThenByDescending(i => i.CreatedAt)
            .Select(i => new
            {
                i.Id,
                i.PharmacyId,
                PharmacyName = i.Pharmacy.Name,
                PharmacyDistrict = i.Pharmacy.District,
                i.MedicineId,
                MedicineNameEn = i.Medicine.NameEn,
                MedicineNameAr = i.Medicine.NameAr,
                MedicineStrength = i.Medicine.Strength,
                i.Level,
                i.State,
                i.ReportCount,
                i.CreatedAt,
                i.ResolvedAt,
                InventoryRecord = _context.InventoryRecords
                    .Where(ir => ir.PharmacyId == i.PharmacyId && ir.MedicineId == i.MedicineId)
                    .Select(ir => new { ir.IsUnderReview, ir.Status })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var items = incidents.Select(i => new AdminIncidentItemViewModel
        {
            Id = i.Id,
            PharmacyId = i.PharmacyId,
            PharmacyName = i.PharmacyName,
            PharmacyDistrict = i.PharmacyDistrict,
            MedicineId = i.MedicineId,
            MedicineNameEn = i.MedicineNameEn,
            MedicineNameAr = i.MedicineNameAr,
            MedicineStrength = i.MedicineStrength,
            Level = i.Level,
            State = i.State,
            ReportCount = i.ReportCount,
            InventoryIsUnderReview = i.InventoryRecord?.IsUnderReview ?? false,
            InventoryStatus = i.InventoryRecord?.Status,
            CreatedAtLocal = EgyptTimeHelper.UtcToEgyptLocal(i.CreatedAt),
            ResolvedAtLocal = i.ResolvedAt.HasValue ? EgyptTimeHelper.UtcToEgyptLocal(i.ResolvedAt.Value) : null
        }).ToList();

        return new AdminIncidentsViewModel
        {
            Header = header,
            SelectedState = stateFilter,
            Incidents = items
        };
    }

    public async Task<ServiceResult<InconsistencyIncident>> ResolveOrDismissIncidentAsync(
        int incidentId,
        IncidentState targetState,
        string reason,
        string actorUserId,
        string actorEmail)
    {
        if (targetState != IncidentState.Resolved && targetState != IncidentState.Dismissed)
        {
            return ServiceResult<InconsistencyIncident>.Failure("Incident can only be Resolved or Dismissed.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult<InconsistencyIncident>.Failure("A reason note is required.");
        }

        var utcNow = DateTime.UtcNow;
        var trimmedReason = reason.Trim();

        return await _context.ExecuteRetryableAsync(async () =>
        {
            var incident = await _context.InconsistencyIncidents
                .Include(i => i.Pharmacy)
                .Include(i => i.Medicine)
                .FirstOrDefaultAsync(i => i.Id == incidentId);

            if (incident is null)
            {
                return ServiceResult<InconsistencyIncident>.Failure("Inconsistency incident not found.");
            }

            if (incident.State != IncidentState.Open && incident.State != IncidentState.Escalated)
            {
                return ServiceResult<InconsistencyIncident>.Failure(
                    $"Incident #{incidentId} is already {incident.State}.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            incident.State = targetState;
            incident.ResolvedAt = utcNow;

            var clearedReview = false;
            if (targetState == IncidentState.Dismissed)
            {
                var inventoryRecord = await _context.InventoryRecords
                    .FirstOrDefaultAsync(ir => ir.PharmacyId == incident.PharmacyId && ir.MedicineId == incident.MedicineId);

                if (inventoryRecord is not null && inventoryRecord.IsUnderReview)
                {
                    inventoryRecord.IsUnderReview = false;
                    inventoryRecord.UnknownReason = null;
                    inventoryRecord.Status = _inventoryService.DeriveStatus(
                        inventoryRecord.Quantity,
                        inventoryRecord.LowStockThreshold);
                    clearedReview = true;
                }
            }

            await _context.SaveChangesAsync();

            var actionName = targetState == IncidentState.Dismissed ? "IncidentDismissed" : "IncidentResolved";
            var reviewNote = clearedReview ? " Cleared InventoryRecord.IsUnderReview." : string.Empty;

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                actionName,
                "InconsistencyIncident",
                incident.Id.ToString(),
                $"{targetState} Incident #{incident.Id} (Pharmacy '{incident.Pharmacy.Name}', Medicine '{incident.Medicine.NameEn}').{reviewNote} Reason: {trimmedReason}");

            await transaction.CommitAsync();
            return ServiceResult<InconsistencyIncident>.Success(incident);
        });
    }

    public async Task<AdminMedicinesViewModel> GetMedicinesAsync(
        string? searchTerm,
        bool? activeFilter,
        CancellationToken cancellationToken = default)
    {
        var header = await BuildHeaderAsync("Medicines", cancellationToken);

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.NameEn)
            .Select(c => new AdminCategoryOptionViewModel
            {
                Id = c.Id,
                NameEn = c.NameEn,
                NameAr = c.NameAr
            })
            .ToListAsync(cancellationToken);

        var query = _context.Medicines
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(m =>
                m.NameEn.Contains(term)
                || m.NameAr.Contains(term)
                || m.GenericName.Contains(term));
        }

        if (activeFilter.HasValue)
        {
            query = query.Where(m => m.IsActive == activeFilter.Value);
        }

        var medicines = await query
            .OrderByDescending(m => m.IsActive)
            .ThenBy(m => m.NameEn)
            .Select(m => new AdminMedicineItemViewModel
            {
                Id = m.Id,
                NameEn = m.NameEn,
                NameAr = m.NameAr,
                GenericName = m.GenericName,
                Strength = m.Strength,
                DosageForm = m.DosageForm,
                PackageSize = m.PackageSize,
                CategoryNameEn = m.Category.NameEn,
                PrescriptionType = m.PrescriptionType,
                IsActive = m.IsActive,
                StockedPharmaciesCount = m.InventoryRecords.Count,
                ReservationCount = m.Reservations.Count
            })
            .ToListAsync(cancellationToken);

        return new AdminMedicinesViewModel
        {
            Header = header,
            SearchTerm = searchTerm,
            ActiveFilter = activeFilter,
            Medicines = medicines,
            Categories = categories,
            NewMedicine = new AddMedicineInputViewModel
            {
                CategoryId = categories.FirstOrDefault()?.Id ?? 0
            }
        };
    }

    public async Task<ServiceResult<Medicine>> AddMedicineAsync(
        AddMedicineInputViewModel input,
        string actorUserId,
        string actorEmail)
    {
        ArgumentNullException.ThrowIfNull(input);

        var category = await _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == input.CategoryId);

        if (category is null)
        {
            return ServiceResult<Medicine>.Failure("Selected category was not found.");
        }

        return await _context.ExecuteRetryableAsync(async () =>
        {
            var medicine = new Medicine
            {
                NameEn = input.NameEn.Trim(),
                NameAr = input.NameAr.Trim(),
                GenericName = input.GenericName.Trim(),
                Strength = input.Strength.Trim(),
                DosageForm = input.DosageForm.Trim(),
                PackageSize = input.PackageSize.Trim(),
                CategoryId = input.CategoryId,
                PrescriptionType = input.PrescriptionType,
                IsActive = true
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();

            _context.Medicines.Add(medicine);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                "MedicineCreated",
                "Medicine",
                medicine.Id.ToString(),
                $"Added medicine '{medicine.NameEn}' ({medicine.NameAr}), {medicine.Strength} {medicine.DosageForm}, Category={category.NameEn}, PrescriptionType={medicine.PrescriptionType}.");

            await transaction.CommitAsync();
            return ServiceResult<Medicine>.Success(medicine);
        });
    }

    public async Task<ServiceResult<Medicine>> ToggleMedicineStatusAsync(
        int medicineId,
        string actorUserId,
        string actorEmail)
    {
        return await _context.ExecuteRetryableAsync(async () =>
        {
            var medicine = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == medicineId);
            if (medicine is null)
            {
                return ServiceResult<Medicine>.Failure("Medicine not found.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            medicine.IsActive = !medicine.IsActive;
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                medicine.IsActive ? "MedicineActivated" : "MedicineDeactivated",
                "Medicine",
                medicine.Id.ToString(),
                $"Set medicine '{medicine.NameEn}' ({medicine.Strength}) IsActive={medicine.IsActive}.");

            await transaction.CommitAsync();
            return ServiceResult<Medicine>.Success(medicine);
        });
    }

    public async Task<AdminAuditLogsViewModel> GetAuditLogsAsync(
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var header = await BuildHeaderAsync("AuditLogs", cancellationToken);

        var clampedPageSize = Math.Clamp(pageSize, 10, 100);
        var totalCount = await _context.AuditLogs.AsNoTracking().CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)clampedPageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);

        var logs = await _context.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((currentPage - 1) * clampedPageSize)
            .Take(clampedPageSize)
            .Select(a => new
            {
                a.Id,
                a.CreatedAt,
                a.ActorEmail,
                a.Action,
                a.TargetEntity,
                a.TargetId,
                a.Details
            })
            .ToListAsync(cancellationToken);

        var items = logs.Select(a => new AdminAuditLogItemViewModel
        {
            Id = a.Id,
            CreatedAtLocal = EgyptTimeHelper.UtcToEgyptLocal(a.CreatedAt),
            ActorEmail = string.IsNullOrWhiteSpace(a.ActorEmail) ? "System" : a.ActorEmail,
            Action = a.Action,
            TargetEntity = a.TargetEntity,
            TargetId = a.TargetId,
            Details = a.Details ?? string.Empty
        }).ToList();

        return new AdminAuditLogsViewModel
        {
            Header = header,
            Logs = items,
            CurrentPage = currentPage,
            PageSize = clampedPageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    private async Task<AdminHeaderViewModel> BuildHeaderAsync(
        string activeTab,
        CancellationToken cancellationToken)
    {
        var pendingVerifications = await _context.Pharmacies
            .AsNoTracking()
            .CountAsync(p => p.VerificationStatus == VerificationStatus.PendingReview, cancellationToken);

        var openOrEscalatedIncidents = await _context.InconsistencyIncidents
            .AsNoTracking()
            .CountAsync(i => i.State == IncidentState.Open || i.State == IncidentState.Escalated, cancellationToken);

        var activeReservations = await _context.Reservations
            .AsNoTracking()
            .CountAsync(r => r.Status == ReservationStatus.PendingConfirmation || r.Status == ReservationStatus.Confirmed, cancellationToken);

        var lowReliabilityVerified = await _context.Pharmacies
            .AsNoTracking()
            .CountAsync(p => p.VerificationStatus == VerificationStatus.Verified && p.ReliabilityScore < LowReliabilityThreshold, cancellationToken);

        return new AdminHeaderViewModel
        {
            ActiveTab = activeTab,
            PendingVerificationsCount = pendingVerifications,
            OpenOrEscalatedIncidentsCount = openOrEscalatedIncidents,
            ActiveReservationsCount = activeReservations,
            LowReliabilityVerifiedPharmaciesCount = lowReliabilityVerified
        };
    }
}
