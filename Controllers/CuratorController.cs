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
    private readonly AdminPagesService _admin;
    private readonly StudentCardService _cards;
    private readonly UserManager<ApplicationUser> _userManager;

    public CuratorController(CuratorService service, UserManager<ApplicationUser> userManager,
        AdminPagesService admin, StudentCardService cards)
    {
        _admin = admin;
        _cards = cards;
        _service = service;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;

    [HttpGet("")]
    public async Task<IActionResult> Group(int? week)
    {
        var model = await _service.GetGroupAsync(UserId, week);
        if (model is null) return NotFound();
        ViewData["Tab"] = week is null ? "students" : "schedule";
        model.Schedule.PrevUrl = Url.Action(nameof(Group), new { week = model.Schedule.Week - 1 })!;
        model.Schedule.TodayUrl = Url.Action(nameof(Group), new { week = 0 })!;
        model.Schedule.NextUrl = Url.Action(nameof(Group), new { week = model.Schedule.Week + 1 })!;
        return View(model);
    }

    [HttpGet("risk")]
    public async Task<IActionResult> Risk(string? month)
    {
        var group = await _service.GetGroupAsync(UserId);
        if (group is null) return NotFound();
        ViewData["GroupName"] = group.GroupName;
        return View(await _admin.GetRiskAsync(month, group.GroupId));
    }

    [HttpGet("risk/export")]
    public async Task<IActionResult> RiskExport(string? month)
    {
        var group = await _service.GetGroupAsync(UserId);
        if (group is null) return NotFound();
        var model = await _admin.GetRiskAsync(month, group.GroupId);
        var rows = model.Rows.Select(r => new[]
        {
            r.FullName, r.Group, r.AbsencePercent.ToString("0.0"), Ui.Num(r.Average), r.Unsatisfactory.ToString(), r.Reason,
            string.Join(", ", model.Problems.GetValueOrDefault(r.Id) ?? new List<string>())
        }).Prepend(new[] { "Студент", "Группа", "Пропуски, %", "Ср. балл", "Неуд.", "Причина", "Проблемные дисциплины" });
        return File(Xlsx.Write(rows), Xlsx.ContentType, $"risk-{model.Month}.xlsx");
    }

    [HttpGet("absences")]
    public async Task<IActionResult> Absences(string? month)
    {
        var model = await _service.GetAbsencesAsync(UserId, month);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("absences/export")]
    public async Task<IActionResult> AbsencesExport(string? month)
    {
        var model = await _service.GetAbsencesAsync(UserId, month);
        if (model is null) return NotFound();
        var rows = model.Rows.Select(r => new[]
        {
            r.Name, r.Date.ToString("dd.MM.yyyy"), r.Subject, "2", r.Excused ? "Справка" : "Без причины", r.Document ?? ""
        }).Prepend(new[] { "Студент", "Дата", "Дисциплина", "Часы", "Причина", "Документ" });
        return File(Xlsx.Write(rows), Xlsx.ContentType, $"absences-{model.Month}.xlsx");
    }

    [HttpPost("absences")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Document(int id, string? document, string? month)
    {
        if (!await _service.SaveDocumentAsync(UserId, id, document)) return NotFound();
        TempData["Saved"] = "Пропуск обновлён";
        return RedirectToAction(nameof(Absences), new { month });
    }

    [HttpGet("student/{id:int}")]
    public async Task<IActionResult> Student(int id)
    {
        if (!await _service.OwnsStudentAsync(UserId, id)) return NotFound();
        var model = await _cards.GetAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("student/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Student(int id, string? comment, bool take)
    {
        if (!await _service.OwnsStudentAsync(UserId, id)) return NotFound();
        await _service.SaveCommentAsync(id, comment, take);
        TempData["Saved"] = take ? "Студент взят в работу" : "Комментарий сохранён";
        return RedirectToAction(nameof(Student), new { id });
    }
}
