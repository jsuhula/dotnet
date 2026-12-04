using BUSSINES.Exceptions;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Text.Json;

namespace PRACTICA.Middlewares
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;
        private readonly IHostEnvironment _env;

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
        {
            _next = next;
            _logger = logger;
            _env = env;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            } catch (Exception ex)
            {
                await HandleResolveException(context, ex);
            }
        }

        private async Task HandleResolveException(HttpContext context, Exception exception)
        {

            var (statusCode, title, detail, isExpected) = exception switch
            {
                NotFoundException ex => (
                    HttpStatusCode.NotFound,
                    "Recurso no encontrado",
                    ex.Message,
                    true
                ),
                BadRequestException ex => (
                    HttpStatusCode.BadRequest,
                    "Solicitud invalida",
                    ex.Message,
                    true
                ),
                ConflictException ex => (
                    HttpStatusCode.Conflict,
                    "Conflicto",
                    ex.Message,
                    true
                ),
                _ => (
                    HttpStatusCode.InternalServerError,
                    "Internal Server Error",
                    _env.IsDevelopment() ? exception.Message : "Error inesperado al procesar la solicitud",
                    false
                )
            };

            if (isExpected)
            {
                _logger.LogWarning($"StatusCode: {statusCode} Message: {detail}");
            }
            else
            {
                _logger.LogError($"StatusCode: {statusCode} Message: {exception.Message} StackTrace: {exception.StackTrace}");
            }

            context.Response.ContentType = "application/problem+json";
            context.Response.StatusCode = (int)statusCode;

            var problemDetails = new ProblemDetails
            {
                Title = title,
                Status = (int)statusCode,
                Detail = detail,
                Instance = context.Request.Path
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(problemDetails));

        }
    }
}
