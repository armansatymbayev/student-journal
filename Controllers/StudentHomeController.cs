using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.Services;

namespace StudentJournal.Controllers;

[Authorize(Roles = Roles.Student)]
[Route("student")]
public class StudentHomeController : Controller
{
    private readonly StudentDashboardService _service;
    private readonly StudentCardService _cards;
    private readonly UserManager<ApplicationUser> _userManager;

    public StudentHomeController(StudentDashboardService service, UserManager<ApplicationUser> userManager, StudentCardService cards)
    {
        _cards = cards;
        _service = service;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? period)
    {
        var model = await _service.GetHomeAsync(_userManager.GetUserId(User)!, period);
        if (model is null)
            return Forbid(); // пользователь с ролью «Студент», но не привязан к группе
        var card = await _cards.GetAsync(model.StudentId);
        ViewData["Card"] = card;
        return View(model);
    }
}
