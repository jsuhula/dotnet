using LOGICA.Models;
using Microsoft.EntityFrameworkCore;

namespace LOGICA.Data;

public class BookingDbContext : DbContext
{
    public BookingDbContext(DbContextOptions<BookingDbContext> options) : base(options) { }

    public virtual DbSet<Category> Categories => Set<Category>();
    public virtual DbSet<Resource> Resources => Set<Resource>();
    public virtual DbSet<Booking> Bookings => Set<Booking>();
    public virtual DbSet<User> Users => Set<User>();
    public virtual DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. MEJOR PRACTICA SENIOR: Global Query Filters para Soft Delete automático
        modelBuilder.Entity<Resource>().HasQueryFilter(r => !r.IsDeleted);
        modelBuilder.Entity<Booking>().HasQueryFilter(b => !b.IsDeleted);

        // 2. Control de Concurrencia Optimista (RowVersion en SQL Server)
        modelBuilder.Entity<Resource>().Property(r => r.RowVersion).IsRowVersion();
        modelBuilder.Entity<Booking>().Property(b => b.RowVersion).IsRowVersion();

        // 3. Mapeo de Entidades y Restricciones
        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.Description).HasMaxLength(300);
        });

        modelBuilder.Entity<Resource>(entity =>
        {
            entity.ToTable("Resources");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.Code).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.Location).HasMaxLength(150);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.LastModifiedBy).HasMaxLength(100);
            entity.Property(e => e.DeletedBy).HasMaxLength(100);

            entity.HasOne(r => r.Category)
                .WithMany(c => c.Resources)
                .HasForeignKey(r => r.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.FullName).HasMaxLength(150);
            entity.Property(e => e.Department).HasMaxLength(100);
            entity.Property(e => e.Role).HasMaxLength(30).IsUnicode(false);
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("Bookings");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.BookingReference).IsUnique();
            entity.Property(e => e.BookingReference).HasMaxLength(36).IsUnicode(false);
            entity.Property(e => e.Title).HasMaxLength(150);
            entity.Property(e => e.Purpose).HasMaxLength(500);
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CancellationReason).HasMaxLength(300);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.LastModifiedBy).HasMaxLength(100);
            entity.Property(e => e.DeletedBy).HasMaxLength(100);

            entity.HasOne(b => b.Resource)
                .WithMany(r => r.Bookings)
                .HasForeignKey(b => b.ResourceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.User)
                .WithMany(u => u.Bookings)
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EntityName).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.EntityId).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.ActionType).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.UserId).HasMaxLength(100);
        });
    }
}
