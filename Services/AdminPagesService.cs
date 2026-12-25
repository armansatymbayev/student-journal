using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Страницы администратора: группы, преподаватели, дисциплины, нагрузка, пользователи, пороги.</summary>
public class AdminPagesService
{
    private readonly AppDbContext _db;
    private readonly AnalyticsService _analytics;
    private readonly ScheduleService _schedule;

    public AdminPagesService(AppDbContext db, AnalyticsService analytics, ScheduleService schedule)
    {
        _db = db;
        _analytics = analytics;
        _schedule = schedule;
    }

    private static string Full(string last, string first, string? middle) =>
        string.Join(' ', new[] { last, first, middle }.Where(p => !string.IsNullOrWhiteSpace(p)));

    // ----------------------------------------------------------------- Группы

    public async Task<AdminGroupsViewModel> GetGroupsAsync(string? q)
    {
        var query = _db.Groups.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var like = q.Trim().ToLower();
            query = query.Where(g => g.Name.ToLower().Contains(like) || g.Specialty.ToLower().Contains(like));
        }
        var list = await query.OrderBy(g => g.Name)
            .Select(g => new
            {
                g.Id, g.Name, g.Specialty, g.Course, Students = g.Students.Count,
                CLast = g.Curator == null ? null : g.Curator.User.LastName,
                CFirst = g.Curator == null ? null : g.Curator.User.FirstName,
                CMiddle = g.Curator == null ? null : g.Curator.User.MiddleName
            }).ToListAsync();

        return new AdminGroupsViewModel
        {
            Query = q?.Trim() ?? "",
            Rows = list.Select(g => new AdminGroupRow(g.Id, g.Name, g.Specialty, g.Course,
                g.CLast == null ? "—" : AnalyticsService.ShortName(g.CLast, g.CFirst!, g.CMiddle), g.Students)).ToList(),
            Curators = await TeacherOptionsAsync()
        };
    }

    public async Task<List<SelectOption>> TeacherOptionsAsync()
    {
        var t = await _db.Teachers.AsNoTracking().OrderBy(x => x.User.LastName)
            .Select(x => new { x.Id, x.User.LastName, x.User.FirstName, x.User.MiddleName }).ToListAsync();
        return t.Select(x => new SelectOption(x.Id.ToString(), AnalyticsService.ShortName(x.LastName, x.FirstName, x.MiddleName))).ToList();
    }

    public async Task<string?> CreateGroupAsync(string name, string specialty, int course, int? curatorId)
    {
        name = (name ?? "").Trim();
        specialty = (specialty ?? "").Trim();
        if (name.Length == 0 || specialty.Length == 0) return "Укажите название группы и специальность";
        if (course is < 1 or > 4) return "Курс должен быть от 1 до 4";
        if (await _db.Groups.AnyAsync(g => g.Name == name)) return "Группа с таким названием уже есть";
        _db.Groups.Add(new Group { Name = name, Specialty = specialty, Course = course, CuratorId = curatorId });
        if (curatorId.HasValue) await AddCuratorRoleAsync(curatorId.Value);
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteGroupAsync(int id)
    {
        var group = await _db.Groups.Include(g => g.Students).FirstOrDefaultAsync(g => g.Id == id);
        if (group is null) return "Группа не найдена";
        if (group.Students.Count > 0) return "В группе есть студенты — сначала переведите или удалите их";
        if (await _db.TeachingAssignments.AnyAsync(a => a.GroupId == id)) return "За группой закреплена нагрузка — удалите её сначала";
        _db.Groups.Remove(group);
        if (group.CuratorId is { } curator && !await _db.Groups.AnyAsync(g => g.CuratorId == curator && g.Id != id))
            await RemoveCuratorRoleAsync(curator);
        await _db.SaveChangesAsync();
        return null;
    }

    // Роль «Куратор» следует за назначением в группу
    private async Task<IdentityUserRole<string>?> CuratorRoleOfAsync(int teacherId)
    {
        var userId = await _db.Teachers.Where(t => t.Id == teacherId).Select(t => t.UserId).FirstOrDefaultAsync();
        var roleId = await _db.Roles.Where(r => r.Name == Roles.Curator).Select(r => r.Id).FirstOrDefaultAsync();
        return userId is null || roleId is null ? null : new IdentityUserRole<string> { UserId = userId, RoleId = roleId };
    }

    private async Task AddCuratorRoleAsync(int teacherId)
    {
        var role = await CuratorRoleOfAsync(teacherId);
        if (role is not null && !await _db.UserRoles.AnyAsync(r => r.UserId == role.UserId && r.RoleId == role.RoleId))
            _db.UserRoles.Add(role);
    }

    private async Task RemoveCuratorRoleAsync(int teacherId)
    {
        var role = await CuratorRoleOfAsync(teacherId);
        if (role is null) return;
        var existing = await _db.UserRoles.FirstOrDefaultAsync(r => r.UserId == role.UserId && r.RoleId == role.RoleId);
        if (existing is not null) _db.UserRoles.Remove(existing);
    }

    public async Task<AdminGroupViewModel?> GetGroupAsync(int id)
    {
        var g = await _db.Groups.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.Id, x.Name, x.Specialty, x.Course }).FirstOrDefaultAsync();
        if (g is null) return null;
        var (from, to) = CuratorService.CurrentMonth();
        var rows = await _analytics.GetStudentRowsAsync(new[] { id }, from, to);
        var avgs = rows.Where(r => r.Average.HasValue).Select(r => r.Average!.Value).ToList();
        var atts = rows.Where(r => r.AttendancePercent.HasValue).Select(r => r.AttendancePercent!.Value).ToList();
        return new AdminGroupViewModel
        {
            Id = g.Id,
            Name = g.Name,
            Subtitle = $"{g.Specialty} · {g.Course} курс · {rows.Count} студентов",
            Average = avgs.Count == 0 ? null : Math.Round(avgs.Average(), 2),
            Attendance = atts.Count == 0 ? null : Math.Round(atts.Average(), 1),
            AtRisk = rows.Count(r => r.AtRisk),
            Rows = rows
        };
    }

    // ------------------------------------------------------------ Преподаватели

    public async Task<List<AdminTeacherRow>> GetTeachersAsync()
    {
        var list = await _db.Teachers.AsNoTracking().OrderBy(t => t.User.LastName)
            .Select(t => new
            {
                t.Id, t.User.LastName, t.User.FirstName, t.User.MiddleName, t.Position, t.User.Email,
                Groups = t.TeachingAssignments.Select(a => a.GroupId).Distinct().Count(),
                Lessons = t.TeachingAssignments.SelectMany(a => a.Lessons).Count()
            }).ToListAsync();
        return list.Select(t => new AdminTeacherRow(t.Id, Full(t.LastName, t.FirstName, t.MiddleName),
            t.Position ?? "—", t.Email ?? "—", t.Groups, t.Lessons * 2)).ToList();
    }

    // -------------------------------------------------------------- Дисциплины

    public async Task<List<AdminSubjectRow>> GetSubjectsAsync()
    {
        var list = await _db.Subjects.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.TotalHours, Teachers = s.TeachingAssignments.Select(a => a.TeacherId).Distinct().Count() })
            .ToListAsync();
        return list.Select(s => new AdminSubjectRow(s.Id, s.Name, s.TotalHours, s.Teachers)).ToList();
    }

    public async Task<string?> CreateSubjectAsync(string name, int? hours)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) return "Укажите название дисциплины";
        if (hours is < 1) return "Количество часов должно быть положительным";
        if (await _db.Subjects.AnyAsync(s => s.Name == name)) return "Такая дисциплина уже есть";
        _db.Subjects.Add(new Subject { Name = name, TotalHours = hours });
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteSubjectAsync(int id)
    {
        var s = await _db.Subjects.FindAsync(id);
        if (s is null) return "Дисциплина не найдена";
        if (await _db.TeachingAssignments.AnyAsync(a => a.SubjectId == id)) return "Дисциплина используется в нагрузке";
        _db.Subjects.Remove(s);
        await _db.SaveChangesAsync();
        return null;
    }

    // ---------------------------------------------------------------- Нагрузка

    public async Task<AdminLoadViewModel> GetLoadAsync()
    {
        var list = await _db.TeachingAssignments.AsNoTracking()
            .OrderBy(a => a.Group.Name).ThenBy(a => a.Subject.Name)
            .Select(a => new
            {
                a.Id, a.AcademicYear, a.Semester,
                TLast = a.Teacher.User.LastName, TFirst = a.Teacher.User.FirstName, TMiddle = a.Teacher.User.MiddleName,
                Subject = a.Subject.Name, Group = a.Group.Name
            }).ToListAsync();
        var subjects = await _db.Subjects.AsNoTracking().OrderBy(s => s.Name).Select(s => new { s.Id, s.Name }).ToListAsync();
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync();
        return new AdminLoadViewModel
        {
            Rows = list.Select(a => new AdminLoadRow(a.Id, AnalyticsService.ShortName(a.TLast, a.TFirst, a.TMiddle),
                a.Subject, a.Group, $"{a.AcademicYear}, {a.Semester} семестр")).ToList(),
            Teachers = await TeacherOptionsAsync(),
            Subjects = subjects.Select(s => new SelectOption(s.Id.ToString(), s.Name)).ToList(),
            Groups = groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList()
        };
    }

    public async Task<string?> CreateAssignmentAsync(int teacherId, int subjectId, int groupId, int semester)
    {
        if (semester is < 1 or > 2) return "Семестр должен быть 1 или 2";
        var start = AnalyticsService.AcademicYearStart(DateOnly.FromDateTime(DateTime.Today));
        var year = $"{start.Year}-{start.Year + 1}";
        if (await _db.TeachingAssignments.AnyAsync(a => a.TeacherId == teacherId && a.SubjectId == subjectId
                && a.GroupId == groupId && a.AcademicYear == year && a.Semester == semester))
            return "Такая нагрузка уже назначена";
        _db.TeachingAssignments.Add(new TeachingAssignment
        {
            TeacherId = teacherId, SubjectId = subjectId, GroupId = groupId, AcademicYear = year, Semester = semester
        });
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteAssignmentAsync(int id)
    {
        var a = await _db.TeachingAssignments.FindAsync(id);
        if (a is null) return "Запись не найдена";
        if (await _db.Lessons.AnyAsync(l => l.TeachingAssignmentId == id)) return "По этой нагрузке уже проведены занятия";
        _db.TeachingAssignments.Remove(a);
        await _db.SaveChangesAsync();
        return null;
    }

    // -------------------------------------------------------------- Расписание

    public async Task<(StudentScheduleViewModel Schedule, List<SelectOption> Groups, int? GroupId)> GetScheduleAsync(int? groupId, int? week)
    {
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync();
        var selected = groupId ?? groups.FirstOrDefault()?.Id;
        var schedule = await _schedule.BuildAsync(
            _db.Lessons.Where(l => l.TeachingAssignment.GroupId == selected), week, false);
        return (schedule, groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList(), selected);
    }

    // --------------------------------------------------------------- Зона риска

    public async Task<AdminRiskViewModel> GetRiskAsync(string? month, int? groupId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearStart = AnalyticsService.AcademicYearStart(today);
        var current = new DateOnly(today.Year, today.Month, 1);
        var start = current;
        if (!string.IsNullOrEmpty(month) && DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var p) && p >= yearStart && p <= current)
            start = p;
        var rows = await _analytics.GetStudentRowsAsync(groupId.HasValue ? new[] { groupId.Value } : null,
            start, start.AddMonths(1).AddDays(-1));
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync();
        return new AdminRiskViewModel
        {
            Month = start.ToString("yyyy-MM"),
            GroupId = groupId,
            Groups = groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList(),
            Rows = rows.Where(r => r.AtRisk).OrderByDescending(r => r.AbsencePercent).ToList()
        };
    }

    // ----------------------------------------------------------------- Отчёты

    public async Task<ReportTable> BuildGroupsReportAsync()
    {
        var (from, to) = CuratorService.CurrentMonth();
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name, g.Specialty }).ToListAsync();
        var rows = await _analytics.GetStudentRowsAsync(null, from, to);
        var table = new ReportTable("Сводка по группам", $"{from:dd.MM.yyyy} — {to:dd.MM.yyyy}", "groups-summary.csv",
            new[] { "Группа", "Специальность", "Студентов", "Ср. балл", "Посещаемость, %", "В зоне риска" }, new List<string[]>());
        foreach (var g in groups)
        {
            var r = rows.Where(x => x.GroupId == g.Id).ToList();
            var avgs = r.Where(x => x.Average.HasValue).Select(x => x.Average!.Value).ToList();
            var atts = r.Where(x => x.AttendancePercent.HasValue).Select(x => x.AttendancePercent!.Value).ToList();
            table.Rows.Add(new[]
            {
                g.Name, g.Specialty, r.Count.ToString(),
                avgs.Count == 0 ? "" : Math.Round(avgs.Average(), 2).ToString("0.00"),
                atts.Count == 0 ? "" : Math.Round(atts.Average(), 1).ToString("0.0"),
                r.Count(x => x.AtRisk).ToString()
            });
        }
        return table;
    }

    // -------------------------------------------------- Пользователи и пороги

    public async Task<List<AdminUserRow>> GetUsersAsync()
    {
        var users = await _db.Users.AsNoTracking().OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Select(u => new { u.Id, u.LastName, u.FirstName, u.MiddleName, u.Email, u.IsActive }).ToListAsync();
        var roles = await (from ur in _db.UserRoles join r in _db.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync();
        string RoleName(string? n) => n switch
        {
            Roles.Admin => "Администратор", Roles.Teacher => "Преподаватель", Roles.Curator => "Куратор", Roles.Student => "Студент", _ => n ?? ""
        };
        return users.Select(u => new AdminUserRow(u.Id, Full(u.LastName, u.FirstName, u.MiddleName), u.Email ?? "—",
            string.Join(", ", roles.Where(r => r.UserId == u.Id).Select(r => RoleName(r.Name)).OrderBy(x => x)), u.IsActive)).ToList();
    }

    public async Task<string?> ToggleUserAsync(string id, string currentUserId)
    {
        if (id == currentUserId) return "Нельзя заблокировать собственную учётную запись";
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return "Пользователь не найден";
        user.IsActive = !user.IsActive;
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task SaveThresholdsAsync(ThresholdsInput input)
    {
        var s = await _db.RiskSettings.FirstAsync();
        s.MaxAbsencePercent = input.MaxAbsencePercent;
        s.MinAverageGrade = input.MinAverageGrade;
        s.MaxUnsatisfactoryGrades = input.MaxUnsatisfactoryGrades;
        s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}
