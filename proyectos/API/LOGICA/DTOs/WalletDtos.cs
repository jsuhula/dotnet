namespace LOGICA.DTOs;

public record DepositRequestDto(
    decimal Amount,
    string Description
);

public record DepositResponseDto(
    Guid WalletId,
    decimal NewBalance,
    long TransactionId,
    string Reference,
    DateTime TimestampUtc
);

public record TransferRequestDto(
    Guid SourceWalletId,
    Guid DestinationWalletId,
    decimal Amount,
    string Description
);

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

public record StatementQueryDto(
    int PageNumber = 1,
    int PageSize = 10,
    DateTime? FromDate = null,
    DateTime? ToDate = null
);

public record StatementItemDto(
    long Id,
    long TransactionId,
    string EntryType,
    decimal Amount,
    decimal BalanceAfter,
    string Description,
    DateTime CreatedAtUtc
);

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int PageNumber,
    int PageSize,
    int TotalPages,
    bool HasPreviousPage,
    bool HasNextPage
);

public record WalletSummaryDto(
    Guid Id,
    int UserId,
    string UserEmail,
    string Currency,
    decimal Balance,
    bool IsLocked,
    DateTime CreatedAtUtc
);
