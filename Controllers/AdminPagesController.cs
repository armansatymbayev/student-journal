using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.Services;
using StudentJournal.ViewModels;

namespace StudentJournal.Controllers;

[Authorize(Roles = Roles.Admin)]
[Route("admin")]
public class AdminPagesController : Controller
{
    private readonly AdminPagesService _service;
    private readonly AnalyticsService _analytics;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminPagesController(AdminPagesService service, AnalyticsService analytics, UserManager<ApplicationUser> userManager)
    {
        _service = service;
        _analytics = analytics;
        _userManager = userManager;
    }

    private IActionResult Back(string action, string? error, string okMessage)
    {
        if (error is null) TempData["Saved"] = okMessage; else TempData["Error"] = error;
        return RedirectToAction(action);
    }

    // ---- Группы
    [HttpGet("groups")]
    public async Task<IActionResult> Groups(string? q) => View(await _service.GetGroupsAsync(q));

    [HttpPost("groups/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateGroup(string name, string specialty, int course, int? curatorId) =>
        Back(nameof(Groups), await _service.CreateGroupAsync(name, specialty, course, curatorId), "Группа добавлена");

    [HttpPost("groups/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGroup(int id) =>
        Back(nameof(Groups), await _service.DeleteGroupAsync(id), "Группа удалена");

    [HttpGet("groups/{id:int}")]
    public async Task<IActionResult> Group(int id)
    {
        var model = await _service.GetGroupAsync(id);
        return model is null ? NotFound() : View(model);
    }

    // ---- Преподаватели
    [HttpGet("teachers")]
    public async Task<IActionResult> Teachers() => View(await _service.GetTeachersAsync());

    // ---- Дисциплины
    [HttpGet("subjects")]
    public async Task<IActionResult> Subjects() => View(await _service.GetSubjectsAsync());

    [HttpPost("subjects/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSubject(string name, int? hours) =>
        Back(nameof(Subjects), await _service.CreateSubjectAsync(name, hours), "Дисциплина добавлена");

    [HttpPost("subjects/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSubject(int id) =>
        Back(nameof(Subjects), await _service.DeleteSubjectAsync(id), "Дисциплина удалена");

    // ---- Нагрузка
    [HttpGet("load")]
    public async Task<IActionResult> Load() => View(await _service.GetLoadAsync());

    [HttpPost("load/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLoad(int teacherId, int subjectId, int groupId, int semester) =>
        Back(nameof(Load), await _service.CreateAssignmentAsync(teacherId, subjectId, groupId, semester), "Нагрузка назначена");

    [HttpPost("load/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLoad(int id) =>
        Back(nameof(Load), await _service.DeleteAssignmentAsync(id), "Нагрузка удалена");

    // ---- Расписание
    [HttpGet("schedule")]
    public async Task<IActionResult> Schedule(int? groupId, int? week)
    {
        var (schedule, groups, selected) = await _service.GetScheduleAsync(groupId, week);
        schedule.PrevUrl = Url.Action(nameof(Schedule), new { groupId = selected, week = schedule.Week - 1 })!;
        schedule.TodayUrl = Url.Action(nameof(Schedule), new { groupId = selected, week = 0 })!;
        schedule.NextUrl = Url.Action(nameof(Schedule), new { groupId = selected, week = schedule.Week + 1 })!;
        ViewData["Groups"] = groups;
        ViewData["GroupId"] = selected;
        return View(schedule);
    }

    // ---- Отчёты
    [HttpGet("reports")]
    public IActionResult Reports() => View();

    [HttpGet("reports/groups.csv")]
    public async Task<IActionResult> GroupsReport() =>
        File(await _service.BuildGroupsReportAsync(), "text/csv; charset=utf-8", "groups-summary.csv");

    // ---- Зона риска
    [HttpGet("risk")]
    public async Task<IActionResult> Risk(string? month, int? groupId) => View(await _service.GetRiskAsync(month, groupId));

    // ---- Пользователи
    [HttpGet("users")]
    public async Task<IActionResult> Users() => View(await _service.GetUsersAsync());

    [HttpPost("users/{id}/toggle")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUser(string id) =>
        Back(nameof(Users), await _service.ToggleUserAsync(id, _userManager.GetUserId(User)!), "Статус пользователя изменён");

    // ---- Пороги зоны риска
    [HttpGet("thresholds")]
    public async Task<IActionResult> Thresholds()
    {
        var s = await _analytics.GetSettingsAsync();
        return View(new ThresholdsInput
        {
            MaxAbsencePercent = s.MaxAbsencePercent,
            MinAverageGrade = s.MinAverageGrade,
            MaxUnsatisfactoryGrades = s.MaxUnsatisfactoryGrades
        });
    }

    [HttpPost("thresholds")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Thresholds(ThresholdsInput input)
    {
        if (!ModelState.IsValid) return View(input);
        await _service.SaveThresholdsAsync(input);
        TempData["Saved"] = "Пороги сохранены";
        return RedirectToAction(nameof(Thresholds));
    }
}
