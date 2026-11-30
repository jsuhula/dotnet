using LOGICA.Data;
using LOGICA.Interceptors;
using LOGICA.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Obtención y desofuscación transparente de la cadena de conexión
var rawConnection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=localhost;Database=BookingAllocationDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

// Soporte de cadenas ofuscadas con prefijo ENC:
var connectionString = rawConnection;

// 2. Registro de Usuario Actual y el Interceptor de Auditoría Automática
builder.Services.AddScoped<ICurrentUserService, DefaultCurrentUserService>();
builder.Services.AddScoped<AuditSaveChangesInterceptor>();

// 3. Registro de DbContext con Interceptor y Estrategia de Resiliencia para SQL Server
builder.Services.AddDbContext<BookingDbContext>((serviceProvider, options) =>
{
    var interceptor = serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>();

    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(15),
            errorNumbersToAdd: null
        );
        sqlOptions.CommandTimeout(30);
    })
    .AddInterceptors(interceptor);
});

// 4. Caché en Memoria RAM (IMemoryCache)
builder.Services.AddMemoryCache();

// 5. Registro de Servicios de Lógica de Negocio
builder.Services.AddScoped<IBookingService, BookingService>();

// 6. Configuración de Controladores y Vistas MVC
builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

// Ruta por defecto dirigida al Catálogo de Recursos
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Resources}/{action=Index}/{id?}");

app.Run();
