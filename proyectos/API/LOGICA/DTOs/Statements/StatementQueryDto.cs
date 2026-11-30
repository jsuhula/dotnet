namespace LOGICA.DTOs.Statements;

public record StatementQueryDto(
    int PageNumber = 1,
    int PageSize = 10,
    DateTime? FromDate = null,
    DateTime? ToDate = null
);
