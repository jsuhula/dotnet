using System;
using System.Collections.Generic;

namespace BUSSINES.Models;

public partial class LedgerEntry
{
    public long Id { get; set; }

    public long TransactionId { get; set; }

    public Guid WalletId { get; set; }

    public string EntryType { get; set; } = null!;

    public decimal Amount { get; set; }

    public decimal BalanceAfter { get; set; }

    public string Description { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }

    public virtual Transaction Transaction { get; set; } = null!;

    public virtual Wallet Wallet { get; set; } = null!;
}
