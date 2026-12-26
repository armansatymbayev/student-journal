using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.Services;
using StudentJournal.ViewModels;

namespace StudentJournal.Controllers;

[Authorize(Roles = Roles.Student)]
[Route("student")]
public class StudentPagesController : Controller
{
    private readonly StudentPagesService _service;
    private readonly UserManager<ApplicationUser> _userManager;

    public StudentPagesController(StudentPagesService service, UserManager<ApplicationUser> userManager)
    {
        _service = service;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;

    [HttpGet("grades")]
    public async Task<IActionResult> Grades(string? semester, string? control, string? q)
    {
        var model = await _service.GetGradesAsync(UserId, semester, control, q);
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("grades/export")]
    public async Task<IActionResult> GradesExport(string? semester)
    {
        var model = await _service.GetGradesAsync(UserId, semester, null, null);
        if (model is null) return Forbid();
        var rows = model.Rows.Select(r => new[]
        {
            r.Subject, r.Teacher, string.Join(" ", r.Grades), Ui.Num(r.Average),
            (r.Absences + r.ExcusedAbsences).ToString(), Ui.ControlName(r.Control)
        }).Prepend(new[] { "Дисциплина", "Преподаватель", "Оценки", "Ср. балл", "Пропуски", "Форма контроля" });
        return File(Xlsx.Write(rows), Xlsx.ContentType, "grades.xlsx");
    }

    [HttpGet("grades/{subjectId:int}")]
    public async Task<IActionResult> Subject(int subjectId)
    {
        var model = await _service.GetSubjectAsync(UserId, subjectId);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("attendance")]
    public async Task<IActionResult> Attendance(string? month, int? subjectId, string? mark)
    {
        var model = await _service.GetAttendanceAsync(UserId, month, subjectId, mark);
        return model is null ? Forbid() : View(model);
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

    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var model = await _service.GetProfileAsync(UserId);
        return model is null ? Forbid() : View(model);
    }

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileInput input)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Forbid();
        if (!ModelState.IsValid) return RedirectToAction(nameof(Profile));

        user.PhoneNumber = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        user.NotifyLessons = input.NotifyLessons;
        user.NotifyGrades = input.NotifyGrades;
        user.NotifyAbsences = input.NotifyAbsences;
        await _userManager.UpdateAsync(user);
        TempData["Saved"] = "Изменения сохранены";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost("profile/password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordInput input)
    {
        var profile = await _service.GetProfileAsync(UserId);
        if (profile is null) return Forbid();

        if (!ModelState.IsValid)
            return View("Profile", profile);

        var user = await _userManager.GetUserAsync(User);
        var result = await _userManager.ChangePasswordAsync(user!, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e.Code == "PasswordMismatch" ? "Текущий пароль указан неверно" : e.Description);
            return View("Profile", profile);
        }

        TempData["Saved"] = "Пароль изменён";
        return RedirectToAction(nameof(Profile));
    }
}
