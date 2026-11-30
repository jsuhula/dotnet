namespace LOGICA.DTOs.Deposits;

public record DepositResponseDto(
    Guid WalletId,
    decimal NewBalance,
    long TransactionId,
    string Reference,
    DateTime TimestampUtc
);
