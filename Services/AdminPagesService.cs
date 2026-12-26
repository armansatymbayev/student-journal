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

        var (from, to) = CuratorService.CurrentMonth();
        var students = (await _analytics.GetStudentRowsAsync(null, from, to)).OrderBy(r => r.FullName).ToList();

        return new AdminGroupsViewModel
        {
            Query = q?.Trim() ?? "",
            Rows = list.Select(g => new AdminGroupRow(g.Id, g.Name, g.Specialty, g.Course,
                g.CLast == null ? "—" : AnalyticsService.ShortName(g.CLast, g.CFirst!, g.CMiddle), g.Students,
                Average(students.Where(r => r.GroupId == g.Id).Select(r => r.Average), 2),
                Average(students.Where(r => r.GroupId == g.Id).Select(r => r.AttendancePercent), 1),
                students.Count(r => r.GroupId == g.Id && r.AtRisk))).ToList(),
            Students = students,
            Curators = await TeacherOptionsAsync()
        };
    }

    private static decimal? Average(IEnumerable<decimal?> values, int digits)
    {
        var list = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return list.Count == 0 ? null : Math.Round(list.Average(), digits);
    }

    public async Task<List<SelectOption>> TeacherOptionsAsync()
    {
        var t = await _db.Teachers.AsNoTracking().OrderBy(x => x.User.LastName)
            .Select(x => new { x.Id, x.User.LastName, x.User.FirstName, x.User.MiddleName }).ToListAsync();
        return t.Select(x => new SelectOption(x.Id.ToString(), AnalyticsService.ShortName(x.LastName, x.FirstName, x.MiddleName))).ToList();
    }

    public async Task<string?> CreateGroupAsync(string name, string specialty, int course, int? curatorId, int? year, int? capacity)
    {
        name = (name ?? "").Trim();
        specialty = (specialty ?? "").Trim();
        if (name.Length == 0 || specialty.Length == 0) return "Укажите название группы и специальность";
        if (course is < 1 or > 4) return "Курс должен быть от 1 до 4";
        if (await _db.Groups.AnyAsync(g => g.Name == name)) return "Группа с таким названием уже есть";
        _db.Groups.Add(new Group { Name = name, Specialty = specialty, Course = course, CuratorId = curatorId, EnrollmentYear = year, Capacity = capacity });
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
            .Select(x => new { x.Id, x.Name, x.Specialty, x.Course,
                CLast = x.Curator == null ? null : x.Curator.User.LastName,
                CFirst = x.Curator == null ? null : x.Curator.User.FirstName,
                CMiddle = x.Curator == null ? null : x.Curator.User.MiddleName }).FirstOrDefaultAsync();
        if (g is null) return null;
        var (from, to) = CuratorService.CurrentMonth();
        var rows = await _analytics.GetStudentRowsAsync(new[] { id }, from, to);
        var avgs = rows.Where(r => r.Average.HasValue).Select(r => r.Average!.Value).ToList();
        var atts = rows.Where(r => r.AttendancePercent.HasValue).Select(r => r.AttendancePercent!.Value).ToList();
        return new AdminGroupViewModel
        {
            Id = g.Id,
            Name = g.Name,
            Subtitle = $"{g.Specialty} · {g.Course} курс · " +
                (g.CLast == null ? "куратор не назначен" : "Куратор " + AnalyticsService.ShortName(g.CLast, g.CFirst!, g.CMiddle)),
            Load = (await _db.TeachingAssignments.AsNoTracking().Where(a => a.GroupId == id).OrderBy(a => a.Subject.Name)
                    .Select(a => new { a.Subject.Name, a.Teacher.User.LastName, a.Teacher.User.FirstName, a.Teacher.User.MiddleName, a.LoadType, a.Hours })
                    .ToListAsync())
                .Select(a => new AdminGroupLoad(a.Name, AnalyticsService.ShortName(a.LastName, a.FirstName, a.MiddleName), a.LoadType, a.Hours))
                .ToList(),
            Average = avgs.Count == 0 ? null : Math.Round(avgs.Average(), 2),
            Attendance = atts.Count == 0 ? null : Math.Round(atts.Average(), 1),
            AtRisk = rows.Count(r => r.AtRisk),
            Rows = rows
        };
    }

    // ------------------------------------------------------------ Преподаватели

    public async Task<List<AdminTeacherRow>> GetTeachersAsync()
    {
        var teachers = await _db.Teachers.AsNoTracking().OrderBy(t => t.User.LastName)
            .Select(t => new { t.Id, t.UserId, t.User.LastName, t.User.FirstName, t.User.MiddleName, t.Department, t.OnLeave })
            .ToListAsync();
        var load = await _db.TeachingAssignments.AsNoTracking()
            .Select(a => new { a.TeacherId, Subject = a.Subject.Name, a.Hours }).ToListAsync();
        var groups = await _db.Groups.AsNoTracking().Where(g => g.CuratorId != null)
            .Select(g => new { g.CuratorId, g.Name }).ToListAsync();

        return teachers.Select(t =>
        {
            var own = load.Where(a => a.TeacherId == t.Id).ToList();
            var curates = string.Join(", ", groups.Where(g => g.CuratorId == t.Id).Select(g => g.Name));
            return new AdminTeacherRow(t.Id, t.UserId, Full(t.LastName, t.FirstName, t.MiddleName), t.Department ?? "—",
                own.Select(a => a.Subject).Distinct().OrderBy(x => x).ToList(), own.Sum(a => a.Hours ?? 0),
                curates.Length == 0 ? "—" : curates, t.OnLeave);
        }).ToList();
    }

    // -------------------------------------------------------------- Дисциплины

    public async Task<AdminSubjectsViewModel> GetSubjectsAsync()
    {
        var list = await _db.Subjects.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        var load = await _db.TeachingAssignments.AsNoTracking()
            .Select(a => new { a.SubjectId, a.TeacherId }).ToListAsync();
        var teachers = await TeacherOptionsAsync();
        var specialties = await _db.Groups.AsNoTracking().Select(g => g.Specialty).Distinct().ToListAsync();

        return new AdminSubjectsViewModel
        {
            Rows = list.Select(s =>
            {
                var teacherId = s.LeadTeacherId ?? load.Where(a => a.SubjectId == s.Id).Select(a => (int?)a.TeacherId).FirstOrDefault();
                var teacher = teachers.FirstOrDefault(t => t.Value == teacherId?.ToString())?.Label ?? "—";
                return new AdminSubjectRow(s.Id, s.Name, s.Code, s.Specialty, s.ControlType, s.TotalHours, teacherId, teacher, s.IsArchived);
            }).ToList(),
            Teachers = teachers,
            Specialties = specialties.OrderBy(x => x).ToList()
        };
    }

    public async Task<string?> SaveSubjectAsync(int? id, string name, string? code, int? hours, string? specialty,
        ControlType control, int? teacherId)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) return "Укажите название дисциплины";
        if (hours is < 1) return "Количество часов должно быть положительным";
        if (await _db.Subjects.AnyAsync(s => s.Name == name && s.Id != (id ?? 0))) return "Такая дисциплина уже есть";

        var subject = id is null ? new Subject() : await _db.Subjects.FindAsync(id.Value);
        if (subject is null) return "Дисциплина не найдена";
        subject.Name = name;
        subject.Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        subject.TotalHours = hours;
        subject.Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim();
        subject.ControlType = control;
        subject.LeadTeacherId = teacherId;
        if (id is null) _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> ArchiveSubjectAsync(int id)
    {
        var s = await _db.Subjects.FindAsync(id);
        if (s is null) return "Дисциплина не найдена";
        s.IsArchived = !s.IsArchived;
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
                a.Id, a.AcademicYear, a.Semester, a.LoadType, a.Hours,
                TLast = a.Teacher.User.LastName, TFirst = a.Teacher.User.FirstName, TMiddle = a.Teacher.User.MiddleName,
                Subject = a.Subject.Name, Group = a.Group.Name
            }).ToListAsync();
        var subjects = await _db.Subjects.AsNoTracking().OrderBy(s => s.Name).Select(s => new { s.Id, s.Name }).ToListAsync();
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync();
        return new AdminLoadViewModel
        {
            Rows = list.Select(a => new AdminLoadRow(a.Id, AnalyticsService.ShortName(a.TLast, a.TFirst, a.TMiddle),
                a.Subject, a.Group, a.LoadType, a.Hours)).ToList(),
            Teachers = await TeacherOptionsAsync(),
            Subjects = subjects.Select(s => new SelectOption(s.Id.ToString(), s.Name)).ToList(),
            Groups = groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList()
        };
    }

    public async Task<string?> CreateAssignmentAsync(int teacherId, int subjectId, int groupId, int semester, LessonType type, int? hours)
    {
        if (semester is < 1 or > 2) return "Семестр должен быть 1 или 2";
        var start = AnalyticsService.AcademicYearStart(DateOnly.FromDateTime(DateTime.Today));
        var year = $"{start.Year}-{start.Year + 1}";
        if (await _db.TeachingAssignments.AnyAsync(a => a.TeacherId == teacherId && a.SubjectId == subjectId
                && a.GroupId == groupId && a.AcademicYear == year && a.Semester == semester))
            return "Такая нагрузка уже назначена";
        _db.TeachingAssignments.Add(new TeachingAssignment
        {
            TeacherId = teacherId, SubjectId = subjectId, GroupId = groupId, AcademicYear = year, Semester = semester, LoadType = type, Hours = hours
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

    public async Task<(StudentScheduleViewModel Schedule, List<SelectOption> Groups, int? GroupId)> GetScheduleAsync(int? groupId, int? teacherId, int? week)
    {
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync();
        var selected = groupId ?? groups.FirstOrDefault()?.Id;
        var schedule = teacherId is null
            ? await _schedule.BuildAsync(_db.Lessons.Where(l => l.TeachingAssignment.GroupId == selected), week, ScheduleDetails.Teacher)
            : await _schedule.BuildAsync(_db.Lessons.Where(l => l.TeachingAssignment.TeacherId == teacherId), week, ScheduleDetails.Group);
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
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name)
            .Select(g => new { g.Id, g.Name, g.Specialty, g.Course }).ToListAsync();
        var risk = rows.Where(r => r.AtRisk).ToList();
        return new AdminRiskViewModel
        {
            Problems = await _analytics.ProblemSubjectsAsync(risk.Select(r => r.Id).ToList(),
                AnalyticsService.RiskFrom(await _analytics.GetSettingsAsync(), start, start.AddMonths(1).AddDays(-1)), start.AddMonths(1).AddDays(-1)),
            GroupInfo = groups.ToDictionary(g => g.Id, g => (g.Specialty, g.Course)),
            TotalStudents = rows.Count,
            Settings = await _analytics.GetSettingsAsync(),
            Month = start.ToString("yyyy-MM"),
            GroupId = groupId,
            Groups = groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList(),
            Rows = rows.Where(r => r.AtRisk).OrderByDescending(r => r.AbsencePercent).ToList()
        };
    }

    // -------------------------------------------------- Пользователи и пороги

    public async Task<List<AdminUserRow>> GetUsersAsync()
    {
        var users = await _db.Users.AsNoTracking().OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Select(u => new { u.Id, u.LastName, u.FirstName, u.MiddleName, u.Email, u.IsActive, u.LastLoginAt }).ToListAsync();
        var roles = await (from ur in _db.UserRoles join r in _db.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync();
        string RoleName(string? n) => n switch
        {
            Roles.Admin => "Администратор", Roles.Teacher => "Преподаватель", Roles.Curator => "Куратор", Roles.Student => "Студент", _ => n ?? ""
        };
        return users.Select(u => new AdminUserRow(u.Id, Full(u.LastName, u.FirstName, u.MiddleName), u.Email ?? "—",
            string.Join(", ", roles.Where(r => r.UserId == u.Id).Select(r => RoleName(r.Name)).OrderBy(x => x)), u.IsActive, u.LastLoginAt)).ToList();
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

    public async Task<List<string>> GroupNamesOfAsync(IReadOnlyCollection<int> studentIds)
    {
        var ids = studentIds.ToList();
        var names = await _db.Students.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => x.Group.Name).ToListAsync();
        return names.Distinct().OrderBy(x => x).ToList();
    }

    public async Task SaveThresholdsAsync(ThresholdsInput input)
    {
        var s = await _db.RiskSettings.FirstAsync();
        s.MaxAbsencePercent = input.MaxAbsencePercent;
        s.MinAverageGrade = input.MinAverageGrade;
        s.MaxUnsatisfactoryGrades = input.MaxUnsatisfactoryGrades;
        s.Period = input.Period;
        s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}
