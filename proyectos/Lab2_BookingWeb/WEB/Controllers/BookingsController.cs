using LOGICA.DTOs.Audit;
using LOGICA.DTOs.Bookings;
using LOGICA.DTOs.Resources;
using LOGICA.Interceptors;
using LOGICA.Services;
using Microsoft.AspNetCore.Mvc;

namespace WEB.Controllers;

public class BookingsController : Controller
{
    private readonly IBookingService _bookingService;
    private readonly ICurrentUserService _currentUserService;

    public BookingsController(IBookingService bookingService, ICurrentUserService currentUserService)
    {
        _bookingService = bookingService;
        _currentUserService = currentUserService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var bookings = await _bookingService.GetActiveBookingsAsync();
        return View(bookings);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? resourceId)
    {
        ViewBag.Resources = await _bookingService.GetResourcesAsync();

        var model = new CreateBookingDto();
        if (resourceId.HasValue)
        {
            model.ResourceId = resourceId.Value;
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBookingDto model)
    {
        if (model.ResourceId <= 0)
        {
            ModelState.AddModelError("ResourceId", "Debe seleccionar un recurso válido.");
        }

        if (string.IsNullOrWhiteSpace(model.Title))
        {
            ModelState.AddModelError("Title", "El título de la actividad o reunión es obligatorio.");
        }

        if (model.EndDateTimeLocal <= model.StartDateTimeLocal)
        {
            ModelState.AddModelError("EndDateTimeLocal", "La fecha y hora de fin debe ser posterior al inicio.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Resources = await _bookingService.GetResourcesAsync();
            return View(model);
        }

        var currentUser = _currentUserService.GetCurrentUserName();
        var (success, errorMessage) = await _bookingService.CreateBookingAsync(model, currentUser);

        if (!success)
        {
            ModelState.AddModelError(string.Empty, errorMessage!);
            ViewBag.Resources = await _bookingService.GetResourcesAsync();
            return View(model);
        }

        TempData["SuccessMessage"] = "¡Reserva confirmada exitosamente sin conflictos de horario!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(long id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            reason = "Cancelada por el usuario solicitante.";

        var currentUser = _currentUserService.GetCurrentUserName();
        var (success, errorMessage) = await _bookingService.CancelBookingAsync(id, reason, currentUser);

        if (!success)
        {
            TempData["ErrorMessage"] = errorMessage;
        }
        else
        {
            TempData["SuccessMessage"] = "Reserva cancelada correctamente (Soft-Delete aplicado).";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> CancelledAudit()
    {
        var cancelledBookings = await _bookingService.GetCancelledBookingsAuditAsync();
        return View(cancelledBookings);
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs()
    {
        var logs = await _bookingService.GetAuditLogsAsync(100);
        return View(logs);
    }
}
