using API.Middleware;
using FluentValidation;
using LOGICA.Data;
using LOGICA.Security;
using LOGICA.Services;
using LOGICA.Validators;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Obtención y Desofuscación transparente de la cadena de conexión
var rawConnection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=localhost;Database=WalletPaymentDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

var connectionString = rawConnection.StartsWith("ENC:")
    ? CryptoHelper.Decrypt(rawConnection[4..])
    : rawConnection;

// 2. Registro de AppDbContext con política de reintentos (Execution Strategy) para SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(15),
            errorNumbersToAdd: null
        );
        sqlOptions.CommandTimeout(30);
    });
});

// 3. Registro de Servicios de Negocio de la Capa LOGICA
builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.AddScoped<ITransferService, TransferService>();

// 4. Registro de Validadores de FluentValidation
builder.Services.AddValidatorsFromAssemblyContaining<DepositRequestValidator>();

// 5. Configuración de Controladores y Formato JSON
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.WriteIndented = true;
    });

// 6. OpenAPI / Swagger nativo (.NET 9/10)
builder.Services.AddOpenApi();

var app = builder.Build();

// 7. Pipeline de Manejo Global de Excepciones (RFC 7807 ProblemDetails)
app.UseMiddleware<ExceptionHandlingMiddleware>();

// 8. Interfaz visual interactiva (Scalar / OpenAPI)
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // Disponible en /scalar/v1
}

// Redireccionar raíz "/" y "/swagger" hacia la documentación interactiva
app.MapGet("/", () => Results.Redirect("/scalar/v1"));
app.MapGet("/swagger", () => Results.Redirect("/scalar/v1"));

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
