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

    private readonly UserAdminService _userAdmin;
    private readonly ScheduleEditService _scheduleEdit;

    private readonly StudentCardService _cards;
    private readonly ReportService _reports;
    private readonly ImportService _import;
    private readonly IEmailSender _email;

    public AdminPagesController(AdminPagesService service, AnalyticsService analytics, UserManager<ApplicationUser> userManager,
        StudentCardService cards, ReportService reports, ImportService import, IEmailSender email,
        UserAdminService userAdmin, ScheduleEditService scheduleEdit)
    {
        _userAdmin = userAdmin;
        _cards = cards;
        _reports = reports;
        _import = import;
        _email = email;
        _scheduleEdit = scheduleEdit;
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
    public async Task<IActionResult> CreateGroup(string name, string specialty, int course, int? curatorId, int? year, int? capacity) =>
        Back(nameof(Groups), await _service.CreateGroupAsync(name, specialty, course, curatorId, year, capacity), "Группа добавлена");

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

    [HttpGet("students/{id:int}")]
    public async Task<IActionResult> Student(int id)
    {
        var model = await _cards.GetAsync(id);
        return model is null ? NotFound() : View(model);
    }

    // ---- Импорт из Excel

    [HttpGet("import/{kind}")]
    public IActionResult ImportTemplate(string kind) =>
        ImportService.Templates.TryGetValue(kind, out var header)
            ? File(Xlsx.Write(new[] { header }), Xlsx.ContentType, $"{kind}.xlsx")
            : NotFound();

    [HttpPost("import/{kind}")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> Import(string kind, IFormFile? file, bool skipErrors)
    {
        if (!ImportService.Templates.ContainsKey(kind)) return NotFound();
        if (file is null || file.Length == 0) TempData["Error"] = "Выберите файл";
        else
        {
            await using var stream = file.OpenReadStream();
            var result = await _import.ImportAsync(kind, stream, skipErrors);
            if (result.Added > 0) TempData["Saved"] = $"Загружено строк: {result.Added}";
            if (result.Errors.Count > 0) TempData["Error"] = string.Join("; ", result.Errors.Take(5));
            if (result.Passwords.Count > 0) TempData["Password"] = string.Join("\n", result.Passwords.Take(50));
        }
        return RedirectToAction(kind == "students" ? nameof(Groups) : kind == "teachers" ? nameof(Teachers) : kind == "subjects" ? nameof(Subjects) : nameof(Load));
    }

    // ---- Преподаватели
    [HttpGet("teachers")]
    public async Task<IActionResult> Teachers() => View(await _service.GetTeachersAsync());

    // ---- Дисциплины
    [HttpGet("subjects")]
    public async Task<IActionResult> Subjects() => View(await _service.GetSubjectsAsync());

    [HttpPost("subjects/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSubject(int? id, string name, string? code, int? hours, string? specialty,
        ControlType control, int? teacherId) =>
        Back(nameof(Subjects), await _service.SaveSubjectAsync(id, name, code, hours, specialty, control, teacherId),
            id is null ? "Дисциплина добавлена" : "Изменения сохранены");

    [HttpPost("subjects/{id:int}/archive")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ArchiveSubject(int id) =>
        Back(nameof(Subjects), await _service.ArchiveSubjectAsync(id), "Готово");

    [HttpPost("subjects/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSubject(int id) =>
        Back(nameof(Subjects), await _service.DeleteSubjectAsync(id), "Дисциплина удалена");

    // ---- Нагрузка
    [HttpGet("load")]
    public async Task<IActionResult> Load() => View(await _service.GetLoadAsync());

    [HttpPost("load/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLoad(int teacherId, int subjectId, int groupId, int semester, LessonType type, int? hours) =>
        Back(nameof(Load), await _service.CreateAssignmentAsync(teacherId, subjectId, groupId, semester, type, hours), "Нагрузка назначена");

    [HttpPost("load/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLoad(int id) =>
        Back(nameof(Load), await _service.DeleteAssignmentAsync(id), "Нагрузка удалена");

    // ---- Расписание
    [HttpGet("schedule")]
    public async Task<IActionResult> Schedule(int? groupId, int? week, string? view, int? teacherId)
    {
        var teachers = await _service.TeacherOptionsAsync();
        var byTeacher = view == "teacher";
        if (byTeacher) teacherId ??= int.TryParse(teachers.FirstOrDefault()?.Value, out var first) ? first : null;
        else teacherId = null;

        var (schedule, groups, selected) = await _service.GetScheduleAsync(groupId, teacherId, week);
        string Link(int w) => Url.Action(nameof(Schedule), new { groupId = selected, week = w, view, teacherId })!;
        schedule.PrevUrl = Link(schedule.Week - 1);
        schedule.TodayUrl = Link(0);
        schedule.NextUrl = Link(schedule.Week + 1);
        ViewData["Groups"] = groups;
        ViewData["GroupId"] = selected;
        ViewData["Teachers"] = teachers;
        ViewData["TeacherId"] = teacherId;
        ViewData["Edit"] = await _scheduleEdit.GetAsync();
        return View(schedule);
    }

    [HttpPost("schedule/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLesson(int groupId, int assignmentId, DateOnly date, int pair, string? room)
    {
        var (error, message) = await _scheduleEdit.CreateAsync(assignmentId, date, pair, room);
        if (error is null) TempData["Saved"] = message; else TempData["Error"] = error;
        var week = date == default ? 0 : ScheduleEditService.WeekOf(date);
        return RedirectToAction(nameof(Schedule), new { groupId, week });
    }

    [HttpPost("schedule/copy")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CopyWeek(int groupId, int week)
    {
        var (error, message) = await _scheduleEdit.CopyWeekAsync(groupId, week);
        if (error is null) TempData["Saved"] = message; else TempData["Error"] = error;
        return RedirectToAction(nameof(Schedule), new { groupId, week = error is null ? week + 1 : week });
    }

    [HttpPost("schedule/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLesson(int id, int groupId, int week)
    {
        var error = await _scheduleEdit.DeleteAsync(id);
        if (error is null) TempData["Saved"] = "Занятие удалено"; else TempData["Error"] = error;
        return RedirectToAction(nameof(Schedule), new { groupId, week });
    }

    // ---- Отчёты
    [HttpGet("reports")]
    public async Task<IActionResult> Reports(ReportQuery query)
    {
        var page = await _reports.BuildAsync(query, null);
        return View(page);
    }

    [HttpGet("reports/download")]
    public async Task<IActionResult> Download(ReportQuery query)
    {
        var page = await _reports.BuildAsync(query, null);
        var table = page.Table;
        return query.Format switch
        {
            "pdf" => View("ReportPrint", table),
            "csv" => File(table.ToCsv(), "text/csv; charset=utf-8", table.FileName),
            _ => File(Xlsx.Write(table.Rows.Prepend(table.Headers)), Xlsx.ContentType,
                Path.ChangeExtension(table.FileName, ".xlsx"))
        };
    }

    // ---- Зона риска
    [HttpGet("risk")]
    public async Task<IActionResult> Risk(string? month, int? groupId) => View(await _service.GetRiskAsync(month, groupId));

    [HttpGet("risk/export")]
    public async Task<IActionResult> RiskExport(string? month, int? groupId)
    {
        var model = await _service.GetRiskAsync(month, groupId);
        var rows = model.Rows.Select(r => new[]
        {
            r.FullName, r.Group, r.AbsencePercent.ToString("0.0"), Ui.Num(r.Average), r.Unsatisfactory.ToString(), r.Reason,
            string.Join(", ", model.Problems.GetValueOrDefault(r.Id) ?? new List<string>())
        }).Prepend(new[] { "Студент", "Группа", "Пропуски, %", "Ср. балл", "Неуд.", "Причина", "Проблемные дисциплины" });
        return File(Xlsx.Write(rows), Xlsx.ContentType, $"risk-{model.Month}.xlsx");
    }

    // ---- Пользователи
    [HttpGet("users")]
    public async Task<IActionResult> Users()
    {
        ViewData["Groups"] = await _userAdmin.GroupOptionsAsync();
        return View(await _service.GetUsersAsync());
    }

    [HttpPost("users/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(UserInput input, int? returnGroup, string? returnTo)
    {
        var (error, password) = await _userAdmin.CreateAsync(input);
        if (error is null)
        {
            TempData["Saved"] = "Пользователь добавлен";
            TempData["Password"] = $"{input.Email?.Trim()} — {password}";
            if (input.Invite) await InviteAsync(input.Email!.Trim(), password!);
        }
        else TempData["Error"] = error;
        if (returnGroup is { } g) return RedirectToAction(nameof(Group), new { id = g });
        return RedirectToAction(returnTo == "teachers" ? nameof(Teachers) : nameof(Users));
    }

    private async Task InviteAsync(string email, string password)
    {
        try
        {
            var link = Url.Action("Login", "Account", null, Request.Scheme);
            await _email.SendAsync(email, "Доступ к электронному журналу КЖПТК",
                $"<p>Для вас создана учётная запись.</p><p>Логин: {email}<br>Временный пароль: <b>{password}</b></p><p><a href=\"{link}\">Войти в журнал</a></p>");
        }
        catch (Exception)
        {
            TempData["Error"] = "Учётная запись создана, но письмо отправить не удалось";
        }
    }

    [HttpGet("users/{id}/edit")]
    public async Task<IActionResult> EditUser(string id)
    {
        var model = await _userAdmin.GetAsync(id);
        if (model is null) return NotFound();
        ViewData["Groups"] = await _userAdmin.GroupOptionsAsync();
        return View(model);
    }

    [HttpPost("users/{id}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(string id, UserInput input)
    {
        input.Id = id;
        var error = await _userAdmin.UpdateAsync(input);
        if (error is null)
        {
            TempData["Saved"] = "Изменения сохранены";
            return RedirectToAction(nameof(Users));
        }
        TempData["Error"] = error;
        return RedirectToAction(nameof(EditUser), new { id });
    }

    [HttpPost("users/{id}/reset-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetUserPassword(string id)
    {
        var (error, email, password) = await _userAdmin.ResetPasswordAsync(id, _userManager.GetUserId(User)!);
        if (error is null)
        {
            TempData["Saved"] = "Пароль сброшен";
            TempData["Password"] = $"{email} — {password}";
        }
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Users));
    }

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
            MaxUnsatisfactoryGrades = s.MaxUnsatisfactoryGrades,
            Period = s.Period
        });
    }

    [HttpGet("thresholds/preview")]
    public async Task<IActionResult> ThresholdsPreview(ThresholdsInput input)
    {
        if (!ModelState.IsValid) return BadRequest();
        var current = await _analytics.RiskIdsAsync(await _analytics.GetSettingsAsync());
        var next = await _analytics.RiskIdsAsync(new RiskSettings
        {
            MaxAbsencePercent = input.MaxAbsencePercent,
            MinAverageGrade = input.MinAverageGrade,
            MaxUnsatisfactoryGrades = input.MaxUnsatisfactoryGrades,
            Period = input.Period
        });
        var changed = new HashSet<int>(current);
        changed.SymmetricExceptWith(next);
        var groups = await _service.GroupNamesOfAsync(changed);
        return Json(new { count = next.Count, diff = next.Count - current.Count, groups });
    }

    [HttpPost("thresholds")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Thresholds(ThresholdsInput input)
    {
        // Поле type="number" всегда отправляет число с точкой, а формы разбираются в русском формате (с запятой)
        input.MaxAbsencePercent = FormNumber(nameof(input.MaxAbsencePercent), input.MaxAbsencePercent);
        input.MinAverageGrade = FormNumber(nameof(input.MinAverageGrade), input.MinAverageGrade);
        ModelState.Clear();
        TryValidateModel(input);

        if (!ModelState.IsValid) return View(input);
        await _service.SaveThresholdsAsync(input);
        TempData["Saved"] = "Пороги сохранены";
        return RedirectToAction(nameof(Thresholds));
    }

    private decimal FormNumber(string name, decimal fallback) =>
        decimal.TryParse(Request.Form[name].ToString().Replace(',', '.'), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
