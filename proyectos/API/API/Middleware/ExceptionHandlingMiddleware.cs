using System.Text.Json;
using FluentValidation;
using LOGICA.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        _logger.LogError(exception, "Excepción procesada por middleware: {Message}", exception.Message);

        var (statusCode, title, detail) = exception switch
        {
            ValidationException vex => (
                StatusCodes.Status400BadRequest,
                "Error de Validación",
                string.Join("; ", vex.Errors.Select(e => e.ErrorMessage))
            ),
            ConcurrencyConflictException cce => (
                StatusCodes.Status409Conflict,
                "Conflicto de Concurrencia",
                cce.Message
            ),
            IdempotencyPayloadMismatchException ipme => (
                StatusCodes.Status409Conflict,
                "Conflicto de Idempotencia",
                ipme.Message
            ),
            InsufficientFundsException ife => (
                StatusCodes.Status400BadRequest,
                "Fondos Insuficientes",
                ife.Message
            ),
            WalletLockedException wle => (
                StatusCodes.Status423Locked,
                "Billetera Bloqueada",
                wle.Message
            ),
            KeyNotFoundException knfe => (
                StatusCodes.Status404NotFound,
                "Recurso No Encontrado",
                knfe.Message
            ),
            ArgumentException ae => (
                StatusCodes.Status400BadRequest,
                "Parámetro Inválido",
                ae.Message
            ),
            InvalidOperationException ioe => (
                StatusCodes.Status400BadRequest,
                "Operación Inválida",
                ioe.Message
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Error Interno del Servidor",
                "Ocurrió un error inesperado al procesar la solicitud."
            )
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsync(JsonSerializer.Serialize(problemDetails));
    }
}
