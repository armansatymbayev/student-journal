using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.Services;
using StudentJournal.ViewModels;

namespace StudentJournal.Controllers;

[Authorize(Roles = Roles.Teacher)]
[Route("teacher")]
public class TeacherController : Controller
{
    private readonly TeacherService _service;
    private readonly UserManager<ApplicationUser> _userManager;

    public TeacherController(TeacherService service, UserManager<ApplicationUser> userManager)
    {
        _service = service;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var model = await _service.GetHomeAsync(UserId);
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("journal")]
    public async Task<IActionResult> Journal(int? lessonId)
    {
        var model = await _service.GetJournalAsync(UserId, lessonId);
        if (model is null) return NotFound();
        model.Saved = TempData["Saved"] as string;
        return View(model);
    }

    [HttpPost("journal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Journal(JournalSaveInput input)
    {
        if (!await _service.SaveJournalAsync(UserId, input))
            return NotFound();
        TempData["Saved"] = "Журнал сохранён";
        return RedirectToAction(nameof(Journal), new { lessonId = input.LessonId });
    }

    [HttpGet("statement")]
    public async Task<IActionResult> Statement(int? assignmentId)
    {
        var model = await _service.GetStatementAsync(UserId, assignmentId);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("schedule")]
    public async Task<IActionResult> Schedule(int? week)
    {
        var model = await _service.GetScheduleAsync(UserId, week);
        if (model is null) return Forbid();
        model.PrevUrl = Url.Action(nameof(Schedule), new { week = model.Week - 1 })!;
        model.TodayUrl = Url.Action(nameof(Schedule), new { week = 0 })!;
        model.NextUrl = Url.Action(nameof(Schedule), new { week = model.Week + 1 })!;
        return View(model);
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Reports(string? type, int? assignmentId)
    {
        var model = await _service.GetReportsAsync(UserId, type, assignmentId);
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("reports/download")]
    public async Task<IActionResult> Download(string type, int assignmentId)
    {
        var file = await _service.BuildReportAsync(UserId, type, assignmentId);
        if (file is null) return NotFound();
        return File(file.ToCsv(), "text/csv; charset=utf-8", file.FileName);
    }

    [HttpGet("reports/print")]
    public async Task<IActionResult> Print(string type, int assignmentId)
    {
        var table = await _service.BuildReportAsync(UserId, type, assignmentId);
        return table is null ? NotFound() : View("ReportPrint", table);
    }
}
