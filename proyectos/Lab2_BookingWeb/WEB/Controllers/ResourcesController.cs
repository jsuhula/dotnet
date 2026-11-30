using LOGICA.Services;
using Microsoft.AspNetCore.Mvc;

namespace WEB.Controllers;

public class ResourcesController : Controller
{
    private readonly IBookingService _bookingService;

    public ResourcesController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? categoryId, string? search)
    {
        ViewBag.Categories = await _bookingService.GetCategoriesAsync();
        ViewBag.SelectedCategory = categoryId;
        ViewBag.SearchTerm = search;

        var resources = await _bookingService.GetResourcesAsync(categoryId, search);
        return View(resources);
    }
}
