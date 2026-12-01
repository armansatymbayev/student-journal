using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.Services;

namespace StudentJournal.Controllers;

[Authorize(Roles = Roles.Admin)]
[Route("admin")]
public class AdminDashboardController : Controller
{
    private readonly AnalyticsService _analytics;
    public AdminDashboardController(AnalyticsService analytics) => _analytics = analytics;

    [HttpGet("")]
    public async Task<IActionResult> Index(int? groupId, string? month)
    {
        var model = await _analytics.GetDashboardAsync(groupId, month);
        return View(model);
    }
}
