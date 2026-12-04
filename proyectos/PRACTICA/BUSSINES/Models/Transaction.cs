using System;
using System.Collections.Generic;

namespace BUSSINES.Models;

public partial class Transaction
{
    public long Id { get; set; }

    public string TransactionReference { get; set; } = null!;

    public Guid? SourceWalletId { get; set; }

    public Guid? DestinationWalletId { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = null!;

    public string TransactionType { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string? FailureReason { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public virtual Wallet? DestinationWallet { get; set; }

    public virtual ICollection<LedgerEntry> LedgerEntries { get; set; } = new List<LedgerEntry>();

    public virtual Wallet? SourceWallet { get; set; }
}
