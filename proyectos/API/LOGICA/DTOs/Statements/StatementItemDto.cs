namespace LOGICA.DTOs.Statements;

public record StatementItemDto(
    long Id,
    long TransactionId,
    string EntryType,
    decimal Amount,
    decimal BalanceAfter,
    string Description,
    DateTime CreatedAtUtc
);
