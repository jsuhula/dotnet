using LOGICA.Data;
using LOGICA.DTOs.Audit;
using LOGICA.DTOs.Bookings;
using LOGICA.DTOs.Categories;
using LOGICA.DTOs.Resources;
using LOGICA.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace LOGICA.Services;

public interface IBookingService
{
    Task<List<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task<List<ResourceItemDto>> GetResourcesAsync(int? categoryId = null, string? search = null, CancellationToken ct = default);
    Task<List<BookingItemDto>> GetActiveBookingsAsync(CancellationToken ct = default);
    Task<List<BookingItemDto>> GetCancelledBookingsAuditAsync(CancellationToken ct = default);
    Task<List<AuditLogItemDto>> GetAuditLogsAsync(int count = 50, CancellationToken ct = default);
    Task<(bool Success, string? ErrorMessage)> CreateBookingAsync(CreateBookingDto dto, string userEmail, CancellationToken ct = default);
    Task<(bool Success, string? ErrorMessage)> CancelBookingAsync(long bookingId, string reason, string userEmail, CancellationToken ct = default);
    Task<ResourceItemDto?> GetResourceByIdAsync(int id, CancellationToken ct = default);
}

public class BookingService : IBookingService
{
    private readonly BookingDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly ILogger<BookingService> _logger;

    private const string CategoriesCacheKey = "Booking_Categories_List";
    private const string ResourcesCacheKey = "Booking_Resources_List";

    public BookingService(
        BookingDbContext context, 
        IMemoryCache cache, 
        ILogger<BookingService> logger)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
    }

    public async Task<List<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
    {
        return await _cache.GetOrCreateAsync(CategoriesCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15);
            entry.SlidingExpiration = TimeSpan.FromMinutes(5);

            return await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryDto(c.Id, c.Name, c.Description))
                .ToListAsync(ct);
        }) ?? new List<CategoryDto>();
    }

    public async Task<List<ResourceItemDto>> GetResourcesAsync(int? categoryId = null, string? search = null, CancellationToken ct = default)
    {
        // 1. Obtener desde Caché en Memoria
        var allResources = await _cache.GetOrCreateAsync(ResourcesCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            entry.SlidingExpiration = TimeSpan.FromMinutes(2);

            _logger.LogInformation("Caché de Recursos expirada. Consultando SQL Server...");

            return await _context.Resources
                .AsNoTracking()
                .Include(r => r.Category)
                .OrderBy(r => r.Code)
                .Select(r => new ResourceItemDto(
                    r.Id,
                    r.CategoryId,
                    r.Category.Name,
                    r.Code,
                    r.Name,
                    r.Location,
                    r.Capacity,
                    r.RequiresApproval,
                    r.IsAvailable
                ))
                .ToListAsync(ct);
        }) ?? new List<ResourceItemDto>();

        // Filtros en memoria sobre el listado cacheado
        var query = allResources.AsEnumerable();

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(r => r.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchLower = search.Trim().ToLowerInvariant();
            query = query.Where(r => r.Code.ToLowerInvariant().Contains(searchLower)
                                  || r.Name.ToLowerInvariant().Contains(searchLower)
                                  || r.Location.ToLowerInvariant().Contains(searchLower));
        }

        return query.ToList();
    }

    public async Task<ResourceItemDto?> GetResourceByIdAsync(int id, CancellationToken ct = default)
    {
        return await _context.Resources
            .AsNoTracking()
            .Include(r => r.Category)
            .Where(r => r.Id == id)
            .Select(r => new ResourceItemDto(
                r.Id,
                r.CategoryId,
                r.Category.Name,
                r.Code,
                r.Name,
                r.Location,
                r.Capacity,
                r.RequiresApproval,
                r.IsAvailable
            ))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<BookingItemDto>> GetActiveBookingsAsync(CancellationToken ct = default)
    {
        // El Global Query Filter filtra automáticamente los registros con IsDeleted == true
        return await _context.Bookings
            .AsNoTracking()
            .Include(b => b.Resource)
            .Include(b => b.User)
            .OrderByDescending(b => b.StartDateTimeUtc)
            .Select(b => new BookingItemDto(
                b.Id,
                b.BookingReference,
                b.ResourceId,
                b.Resource.Code,
                b.Resource.Name,
                b.UserId,
                b.User.Email,
                b.Title,
                b.Purpose,
                b.StartDateTimeUtc,
                b.EndDateTimeUtc,
                b.Status,
                b.CreatedAtUtc,
                b.CreatedBy,
                b.IsDeleted,
                b.CancellationReason
            ))
            .ToListAsync(ct);
    }

    public async Task<List<BookingItemDto>> GetCancelledBookingsAuditAsync(CancellationToken ct = default)
    {
        // REGLA SENIOR: Uso de IgnoreQueryFilters() para auditar registros con Soft-Delete
        return await _context.Bookings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(b => b.Resource)
            .Include(b => b.User)
            .Where(b => b.IsDeleted)
            .OrderByDescending(b => b.DeletedAtUtc)
            .Select(b => new BookingItemDto(
                b.Id,
                b.BookingReference,
                b.ResourceId,
                b.Resource.Code,
                b.Resource.Name,
                b.UserId,
                b.User.Email,
                b.Title,
                b.Purpose,
                b.StartDateTimeUtc,
                b.EndDateTimeUtc,
                b.Status,
                b.CreatedAtUtc,
                b.CreatedBy,
                b.IsDeleted,
                b.CancellationReason
            ))
            .ToListAsync(ct);
    }

    public async Task<List<AuditLogItemDto>> GetAuditLogsAsync(int count = 50, CancellationToken ct = default)
    {
        return await _context.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(count)
            .Select(a => new AuditLogItemDto(
                a.Id,
                a.EntityName,
                a.EntityId,
                a.ActionType,
                a.OldValues,
                a.NewValues,
                a.AffectedColumns,
                a.UserId,
                a.TimestampUtc
            ))
            .ToListAsync(ct);
    }

    public async Task<(bool Success, string? ErrorMessage)> CreateBookingAsync(
        CreateBookingDto dto, 
        string userEmail, 
        CancellationToken ct = default)
    {
        var startUtc = DateTime.SpecifyKind(dto.StartDateTimeLocal, DateTimeKind.Local).ToUniversalTime();
        var endUtc = DateTime.SpecifyKind(dto.EndDateTimeLocal, DateTimeKind.Local).ToUniversalTime();

        if (endUtc <= startUtc)
        {
            return (false, "La fecha de fin debe ser estrictamente posterior a la fecha de inicio.");
        }

        // 1. CONDICIÓN MATEMÁTICA Y ATÓMICA DE SOLAPAMIENTO EN SQL SERVER:
        // Conflicto ocurre si: (Inicio_Existente < Fin_Nuevo) AND (Fin_Existente > Inicio_Nuevo)
        // El Global Query Filter descarta automáticamente las reservas eliminadas
        var hasConflict = await _context.Bookings
            .AsNoTracking()
            .AnyAsync(b => b.ResourceId == dto.ResourceId
                        && b.Status != "Cancelled"
                        && b.StartDateTimeUtc < endUtc
                        && b.EndDateTimeUtc > startUtc, ct);

        if (hasConflict)
        {
            _logger.LogWarning("Solapamiento de horario detectado para recurso {ResourceId} entre {Start} y {End}",
                dto.ResourceId, startUtc, endUtc);
            return (false, "El recurso ya se encuentra reservado en el rango de horario seleccionado. Por favor elija otro intervalo o recurso.");
        }

        // Obtener usuario predeterminado si no se especifica
        var userId = dto.UserId;
        if (userId <= 0)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == userEmail, ct)
                       ?? await _context.Users.FirstAsync(ct);
            userId = user.Id;
        }

        var booking = new Booking
        {
            ResourceId = dto.ResourceId,
            UserId = userId,
            Title = dto.Title,
            Purpose = dto.Purpose,
            StartDateTimeUtc = startUtc,
            EndDateTimeUtc = endUtc,
            Status = "Confirmed",
            CreatedBy = userEmail
        };

        _context.Bookings.Add(booking);

        // El AuditSaveChangesInterceptor registrará automáticamente la auditoría en AuditLogs
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Reserva #{Id} creada exitosamente para recurso {ResourceId} por {User}",
            booking.Id, booking.ResourceId, userEmail);

        return (true, null);
    }

    public async Task<(bool Success, string? ErrorMessage)> CancelBookingAsync(
        long bookingId, 
        string reason, 
        string userEmail, 
        CancellationToken ct = default)
    {
        var booking = await _context.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (booking == null)
            return (false, "La reserva no fue encontrada o ya se encuentra cancelada.");

        // Borrado Lógico (Soft-Delete)
        booking.IsDeleted = true;
        booking.CancellationReason = reason;
        booking.DeletedAtUtc = DateTime.UtcNow;
        booking.DeletedBy = userEmail;
        booking.Status = "Cancelled";

        // El AuditSaveChangesInterceptor registrará la acción como SOFT_DELETE en AuditLogs
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Reserva #{Id} cancelada (Soft-Delete) por {User}. Motivo: {Reason}",
            bookingId, userEmail, reason);

        return (true, null);
    }
}
