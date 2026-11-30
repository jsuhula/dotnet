namespace LOGICA.DTOs.Wallets;

public record WalletSummaryDto(
    Guid Id,
    int UserId,
    string UserEmail,
    string Currency,
    decimal Balance,
    bool IsLocked,
    DateTime CreatedAtUtc
);
