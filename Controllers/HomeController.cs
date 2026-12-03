using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Tawafar_v1.Models;
using Tawafar_v1.Services;

namespace Tawafar_v1.Controllers;

public class HomeController(IMedicineSearchService medicineSearchService) : Controller
{
    private readonly IMedicineSearchService _medicineSearchService = medicineSearchService;

    [HttpGet]
    public async Task<IActionResult> Index(
        string? query,
        int? categoryId,
        bool showOutOfStock = false,
        string? area = null,
        double? userLatitude = null,
        double? userLongitude = null,
        CancellationToken cancellationToken = default)
    {
        var model = await _medicineSearchService.SearchAsync(
            query,
            categoryId,
            showOutOfStock,
            area,
            userLatitude,
            userLongitude,
            cancellationToken);

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
