using FluentValidation;
using LOGICA.DTOs.Common;
using LOGICA.DTOs.Deposits;
using LOGICA.DTOs.Statements;
using LOGICA.DTOs.Wallets;
using LOGICA.Services;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/v1/wallets")]
public class WalletsController : ControllerBase
{
    private readonly IWalletService _walletService;
    private readonly IValidator<DepositRequestDto> _depositValidator;

    public WalletsController(
        IWalletService walletService,
        IValidator<DepositRequestDto> depositValidator)
    {
        _walletService = walletService;
        _depositValidator = depositValidator;
    }

    /// <summary>
    /// Consulta el saldo y datos generales de una billetera por su ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<WalletSummaryDto>> GetById(Guid id, CancellationToken ct)
    {
        var wallet = await _walletService.GetWalletByIdAsync(id, ct);
        return Ok(wallet);
    }

    /// <summary>
    /// Ejecuta un depósito de fondos en la billetera especificada de manera atómica.
    /// </summary>
    [HttpPost("{id:guid}/deposit")]
    public async Task<ActionResult<DepositResponseDto>> Deposit(
        Guid id, 
        [FromBody] DepositRequestDto request, 
        CancellationToken ct)
    {
        await _depositValidator.ValidateAndThrowAsync(request, ct);
        var result = await _walletService.DepositAsync(id, request, ct);
        return Ok(result);
    }

    /// <summary>
    /// Consulta el historial paginado de movimientos contables (Statement) con AsNoTracking y proyección.
    /// </summary>
    [HttpGet("{id:guid}/statement")]
    public async Task<ActionResult<PagedResult<StatementItemDto>>> GetStatement(
        Guid id,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default)
    {
        var query = new StatementQueryDto(pageNumber, pageSize, fromDate, toDate);
        var result = await _walletService.GetStatementAsync(id, query, ct);
        return Ok(result);
    }
}
