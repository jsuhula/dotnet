using System;
using System.Collections.Generic;
using LOGICA.Models;
using Microsoft.EntityFrameworkCore;

namespace LOGICA.Data;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<IdempotencyKey> IdempotencyKeys { get; set; }

    public virtual DbSet<LedgerEntry> LedgerEntries { get; set; }

    public virtual DbSet<Transaction> Transactions { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Wallet> Wallets { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    //warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
        => optionsBuilder.UseSqlServer("Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.UseCollation("Latin1_General_100_BIN2_UTF8");

        modelBuilder.Entity<IdempotencyKey>(entity =>
        {
            entity.HasKey(e => e.Key);

            entity.HasIndex(e => e.ExpiresAtUtc, "IX_IdempotencyKeys_ExpiresAtUtc");

            entity.Property(e => e.Key)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("(sysutcdatetime())", "DF_IdempotencyKeys_CreatedAtUtc");
            entity.Property(e => e.RequestHash)
                .HasMaxLength(64)
                .IsUnicode(false);
            entity.Property(e => e.RequestPath).HasMaxLength(200);
        });

        modelBuilder.Entity<LedgerEntry>(entity =>
        {
            entity.HasIndex(e => new { e.WalletId, e.CreatedAtUtc }, "IX_LedgerEntries_Wallet_History").IsDescending(false, true);

            entity.Property(e => e.Amount).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.BalanceAfter).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("(sysutcdatetime())", "DF_LedgerEntries_CreatedAtUtc");
            entity.Property(e => e.Description).HasMaxLength(200);
            entity.Property(e => e.EntryType)
                .HasMaxLength(10)
                .IsUnicode(false);

            entity.HasOne(d => d.Transaction).WithMany(p => p.LedgerEntries)
                .HasForeignKey(d => d.TransactionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_LedgerEntries_Transaction");

            entity.HasOne(d => d.Wallet).WithMany(p => p.LedgerEntries)
                .HasForeignKey(d => d.WalletId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_LedgerEntries_Wallet");
        });

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.HasIndex(e => new { e.DestinationWalletId, e.CreatedAtUtc }, "IX_Transactions_DestinationWallet").IsDescending(false, true);

            entity.HasIndex(e => new { e.SourceWalletId, e.CreatedAtUtc }, "IX_Transactions_SourceWallet").IsDescending(false, true);

            entity.HasIndex(e => e.TransactionReference, "UQ_Transactions_Reference").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("(sysutcdatetime())", "DF_Transactions_CreatedAtUtc");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .IsUnicode(false);
            entity.Property(e => e.FailureReason).HasMaxLength(250);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.TransactionReference)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.TransactionType)
                .HasMaxLength(20)
                .IsUnicode(false);

            entity.HasOne(d => d.DestinationWallet).WithMany(p => p.TransactionDestinationWallets)
                .HasForeignKey(d => d.DestinationWalletId)
                .HasConstraintName("FK_Transactions_DestinationWallet");

            entity.HasOne(d => d.SourceWallet).WithMany(p => p.TransactionSourceWallets)
                .HasForeignKey(d => d.SourceWalletId)
                .HasConstraintName("FK_Transactions_SourceWallet");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.Email, "UQ_Users_Email").IsUnique();

            entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("(sysutcdatetime())", "DF_Users_CreatedAtUtc");
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.FullName).HasMaxLength(150);
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_Users_IsActive");
        });

        modelBuilder.Entity<Wallet>(entity =>
        {
            entity.HasKey(e => e.Id).IsClustered(false);

            entity.HasIndex(e => e.UserId, "CIX_Wallets_UserId").IsClustered();

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_Wallets_Id");
            entity.Property(e => e.Balance).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("(sysutcdatetime())", "DF_Wallets_CreatedAtUtc");
            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .IsUnicode(false);
            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.UpdatedAtUtc).HasDefaultValueSql("(sysutcdatetime())", "DF_Wallets_UpdatedAtUtc");

            entity.HasOne(d => d.User).WithMany(p => p.Wallets)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK_Wallets_Users");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
