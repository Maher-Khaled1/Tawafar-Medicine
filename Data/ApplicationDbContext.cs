using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Models;

namespace Tawafar_v1.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Medicine> Medicines => Set<Medicine>();
    public DbSet<Pharmacy> Pharmacies => Set<Pharmacy>();
    public DbSet<InventoryRecord> InventoryRecords => Set<InventoryRecord>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<AvailabilityConfirmation> AvailabilityConfirmations => Set<AvailabilityConfirmation>();
    public DbSet<InconsistencyIncident> InconsistencyIncidents => Set<InconsistencyIncident>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.CredibilityWeight).HasDefaultValue(1.0);
        });

        builder.Entity<Category>(entity =>
        {
            entity.HasIndex(c => c.NameEn).IsUnique();
        });

        builder.Entity<Medicine>(entity =>
        {
            entity.HasIndex(m => m.NameEn);
            entity.HasIndex(m => m.NameAr);
            entity.HasIndex(m => m.GenericName);

            entity.HasOne(m => m.Category)
                .WithMany(c => c.Medicines)
                .HasForeignKey(m => m.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Pharmacy>(entity =>
        {
            entity.HasIndex(p => p.LicenseNumber).IsUnique();
            entity.HasIndex(p => new { p.VerificationStatus, p.Governorate });

            entity.Property(p => p.ReliabilityScore).HasDefaultValue(65.0);
            entity.Property(p => p.InventoryAccuracyScore).HasDefaultValue(65.0);

            entity.HasOne(p => p.OwnerUser)
                .WithMany(u => u.OwnedPharmacies)
                .HasForeignKey(p => p.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<InventoryRecord>(entity =>
        {
            entity.HasIndex(i => new { i.PharmacyId, i.MedicineId }).IsUnique();
            entity.Property(i => i.LowStockThreshold).HasDefaultValue(5);

            entity.HasOne(i => i.Pharmacy)
                .WithMany(p => p.InventoryRecords)
                .HasForeignKey(i => i.PharmacyId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Medicine)
                .WithMany(m => m.InventoryRecords)
                .HasForeignKey(i => i.MedicineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Reservation>(entity =>
        {
            entity.HasIndex(r => new { r.UserId, r.Status });
            entity.HasIndex(r => new { r.PharmacyId, r.Status });

            entity.HasOne(r => r.User)
                .WithMany(u => u.Reservations)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Pharmacy)
                .WithMany(p => p.Reservations)
                .HasForeignKey(r => r.PharmacyId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Medicine)
                .WithMany(m => m.Reservations)
                .HasForeignKey(r => r.MedicineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AvailabilityConfirmation>(entity =>
        {
            entity.HasIndex(a => new { a.PharmacyId, a.MedicineId, a.CreatedAt });

            entity.HasOne(a => a.User)
                .WithMany(u => u.AvailabilityConfirmations)
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Pharmacy)
                .WithMany(p => p.AvailabilityConfirmations)
                .HasForeignKey(a => a.PharmacyId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Medicine)
                .WithMany(m => m.AvailabilityConfirmations)
                .HasForeignKey(a => a.MedicineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<InconsistencyIncident>(entity =>
        {
            entity.HasIndex(i => new { i.PharmacyId, i.MedicineId, i.State });

            entity.HasOne(i => i.Pharmacy)
                .WithMany(p => p.InconsistencyIncidents)
                .HasForeignKey(i => i.PharmacyId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Medicine)
                .WithMany(m => m.InconsistencyIncidents)
                .HasForeignKey(i => i.MedicineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(a => a.CreatedAt);

            entity.HasOne(a => a.ActorUser)
                .WithMany(u => u.AuditLogs)
                .HasForeignKey(a => a.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
