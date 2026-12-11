using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SportsEquipmentBorrowing.Models.Entities;

namespace SportsEquipmentBorrowing.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Equipment> Equipments => Set<Equipment>();
    public DbSet<BorrowRequest> BorrowRequests => Set<BorrowRequest>();
    public DbSet<BorrowDetail> BorrowDetails => Set<BorrowDetail>();
    public DbSet<ReturnRecord> ReturnRecords => Set<ReturnRecord>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.HasIndex(u => u.UserCode)
                .IsUnique()
                .HasFilter("[UserCode] IS NOT NULL");
        });

        builder.Entity<Equipment>(entity =>
        {
            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.RowVersion).IsRowVersion();

            entity.HasOne(e => e.Category)
                .WithMany(c => c.Equipments)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Equipment_NonNegativeQuantities",
                    "[TotalQuantity] >= 0 AND [AvailableQuantity] >= 0 AND [ReservedQuantity] >= 0 AND [BorrowedQuantity] >= 0 AND [DamagedQuantity] >= 0 AND [MaintenanceQuantity] >= 0 AND [LostQuantity] >= 0");
                t.HasCheckConstraint("CK_Equipment_TotalMatchesSum",
                    "[TotalQuantity] = [AvailableQuantity] + [ReservedQuantity] + [BorrowedQuantity] + [DamagedQuantity] + [MaintenanceQuantity] + [LostQuantity]");
            });
        });

        builder.Entity<BorrowRequest>(entity =>
        {
            entity.HasIndex(br => br.RequestCode).IsUnique();

            entity.HasOne(br => br.User)
                .WithMany(u => u.BorrowRequests)
                .HasForeignKey(br => br.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(br => br.ApprovedBy)
                .WithMany()
                .HasForeignKey(br => br.ApprovedById)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(br => br.HandoverBy)
                .WithMany()
                .HasForeignKey(br => br.HandoverById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<BorrowDetail>(entity =>
        {
            entity.HasIndex(bd => new { bd.BorrowRequestId, bd.EquipmentId }).IsUnique();

            entity.HasOne(bd => bd.BorrowRequest)
                .WithMany(br => br.BorrowDetails)
                .HasForeignKey(bd => bd.BorrowRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(bd => bd.Equipment)
                .WithMany(e => e.BorrowDetails)
                .HasForeignKey(bd => bd.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_BorrowDetail_PositiveQty", "[RequestedQuantity] > 0");
            });
        });

        builder.Entity<ReturnRecord>(entity =>
        {
            entity.HasOne(rr => rr.BorrowDetail)
                .WithMany(bd => bd.ReturnRecords)
                .HasForeignKey(rr => rr.BorrowDetailId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rr => rr.ReceivedBy)
                .WithMany()
                .HasForeignKey(rr => rr.ReceivedById)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ReturnRecord_ValidQuantities",
                    "[ReturnedGoodQty] >= 0 AND [DamagedQty] >= 0 AND [LostQty] >= 0 AND ([ReturnedGoodQty] + [DamagedQty] + [LostQty]) > 0");
            });
        });

        builder.Entity<Notification>(entity =>
        {
            entity.HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(n => n.BorrowRequest)
                .WithMany(br => br.Notifications)
                .HasForeignKey(n => n.BorrowRequestId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.HasOne(al => al.Actor)
                .WithMany()
                .HasForeignKey(al => al.ActorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
