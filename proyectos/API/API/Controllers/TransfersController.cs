using FluentValidation;
using LOGICA.DTOs.Transfers;
using LOGICA.Services;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/v1/transfers")]
public class TransfersController : ControllerBase
{
    private readonly ITransferService _transferService;
    private readonly IValidator<TransferRequestDto> _transferValidator;

    public TransfersController(
        ITransferService transferService,
        IValidator<TransferRequestDto> transferValidator)
    {
        _transferService = transferService;
        _transferValidator = transferValidator;
    }

    /// <summary>
    /// Ejecuta una transferencia atómica de fondos entre dos billeteras con Idempotencia y Concurrencia Optimista.
    /// </summary>
    /// <param name="idempotencyKey">Clave UUID única de idempotencia enviada en el encabezado.</param>
    /// <param name="request">Datos de la transferencia.</param>
    /// <param name="ct">Token de cancelación.</param>
    [HttpPost]
    public async Task<ActionResult<TransferResponseDto>> Transfer(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] TransferRequestDto request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Encabezado Requerido",
                Detail = "El encabezado HTTP 'Idempotency-Key' es obligatorio para procesar transferencias.",
                Instance = HttpContext.Request.Path
            });
        }

        await _transferValidator.ValidateAndThrowAsync(request, ct);

        var result = await _transferService.ExecuteTransferAsync(
            idempotencyKey, 
            request, 
            HttpContext.Request.Path, 
            ct);

        return Ok(result);
    }
}
