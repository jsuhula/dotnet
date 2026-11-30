namespace LOGICA.DTOs.Deposits;

public record DepositRequestDto(
    decimal Amount,
    string Description
);
