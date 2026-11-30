namespace LOGICA.DTOs.Transfers;

public record TransferResponseDto(
    long TransactionId,
    string TransactionReference,
    Guid SourceWalletId,
    Guid DestinationWalletId,
    decimal Amount,
    string Currency,
    decimal SourceBalanceAfter,
    string Status,
    DateTime TimestampUtc
);
