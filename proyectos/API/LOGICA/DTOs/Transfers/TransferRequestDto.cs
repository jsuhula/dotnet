namespace LOGICA.DTOs.Transfers;

public record TransferRequestDto(
    Guid SourceWalletId,
    Guid DestinationWalletId,
    decimal Amount,
    string Description
);
