using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.Services;

namespace StudentJournal.Controllers;

[Authorize(Roles = Roles.Curator)]
[Route("curator")]
public class CuratorController : Controller
{
    private readonly CuratorService _service;
    private readonly UserManager<ApplicationUser> _userManager;

    public CuratorController(CuratorService service, UserManager<ApplicationUser> userManager)
    {
        _service = service;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;

    [HttpGet("")]
    public async Task<IActionResult> Group()
    {
        var model = await _service.GetGroupAsync(UserId);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("risk")]
    public async Task<IActionResult> Risk()
    {
        var model = await _service.GetGroupAsync(UserId);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("absences")]
    public async Task<IActionResult> Absences()
    {
        var model = await _service.GetGroupAsync(UserId);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("student/{id:int}")]
    public async Task<IActionResult> Student(int id)
    {
        var model = await _service.GetStudentAsync(UserId, id);
        return model is null ? NotFound() : View(model);
    }
}
