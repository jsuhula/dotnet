using System;
using System.Collections.Generic;

namespace BUSSINES.Models;

public partial class Wallet
{
    public Guid Id { get; set; }

    public int UserId { get; set; }

    public string Currency { get; set; } = null!;

    public decimal Balance { get; set; }

    public bool IsLocked { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<LedgerEntry> LedgerEntries { get; set; } = new List<LedgerEntry>();

    public virtual ICollection<Transaction> TransactionDestinationWallets { get; set; } = new List<Transaction>();

    public virtual ICollection<Transaction> TransactionSourceWallets { get; set; } = new List<Transaction>();

    public virtual User User { get; set; } = null!;
}
