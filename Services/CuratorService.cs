using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Данные кабинета куратора: своя группа, зона риска, карточка студента.</summary>
public class CuratorService
{
    private readonly AppDbContext _db;
    private readonly AnalyticsService _analytics;
    public CuratorService(AppDbContext db, AnalyticsService analytics, ScheduleService schedule) { _db = db; _analytics = analytics; _schedule = schedule; }
    private readonly ScheduleService _schedule;

    public static (DateOnly From, DateOnly To) CurrentMonth()
    {
        var t = DateOnly.FromDateTime(DateTime.Today);
        var from = new DateOnly(t.Year, t.Month, 1);
        return (from, from.AddMonths(1).AddDays(-1));
    }

    private async Task<(int Id, string Name, string Specialty, int Course)?> FindGroupAsync(string userId)
    {
        var g = await _db.Groups.AsNoTracking()
            .Where(x => x.Curator != null && x.Curator.UserId == userId)
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Specialty, x.Course }).FirstOrDefaultAsync();
        return g is null ? null : (g.Id, g.Name, g.Specialty, g.Course);
    }

    /// <summary>Число студентов группы куратора в зоне риска (бейдж в сайдбаре).</summary>
    public async Task<int> GetRiskCountAsync(string userId)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return 0;
        var (from, to) = CurrentMonth();
        var rows = await _analytics.GetStudentRowsAsync(new[] { g.Value.Id }, from, to);
        return rows.Count(r => r.AtRisk);
    }

    public async Task<CuratorGroupViewModel?> GetGroupAsync(string userId, int? week = null)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return null;
        var (from, to) = CurrentMonth();
        var rows = await _analytics.GetStudentRowsAsync(new[] { g.Value.Id }, from, to);

        var avgs = rows.Where(r => r.Average.HasValue).Select(r => r.Average!.Value).ToList();
        var atts = rows.Where(r => r.AttendancePercent.HasValue).Select(r => r.AttendancePercent!.Value).ToList();
        var groupId = g.Value.Id;
        var emails = await _db.Students.AsNoTracking().Where(x => x.GroupId == groupId && x.User.Email != null)
            .Select(x => x.User.Email!).ToListAsync();
        var assignments = await _db.TeachingAssignments.AsNoTracking().Where(x => x.GroupId == groupId)
            .Select(x => new
            {
                Subject = x.Subject.Name, x.Subject.ControlType,
                x.Teacher.User.LastName, x.Teacher.User.FirstName, x.Teacher.User.MiddleName
            }).ToListAsync();

        return new CuratorGroupViewModel
        {
            GroupId = groupId,
            Emails = emails,
            Subjects = assignments.OrderBy(x => x.Subject)
                .Select(x => new CuratorSubjectRow(x.Subject, AnalyticsService.ShortName(x.LastName, x.FirstName, x.MiddleName), x.ControlType))
                .ToList(),
            Schedule = await _schedule.BuildAsync(_db.Lessons.Where(l => l.TeachingAssignment.GroupId == groupId), week, ScheduleDetails.Teacher),
            GroupName = g.Value.Name,
            Subtitle = $"{g.Value.Specialty} · {g.Value.Course} курс · Вы — куратор группы",
            Students = rows.Count,
            Average = avgs.Count == 0 ? null : Math.Round(avgs.Average(), 2),
            Attendance = atts.Count == 0 ? null : Math.Round(atts.Average(), 1),
            AtRisk = rows.Count(r => r.AtRisk),
            Month = AnalyticsService.MonthNames[from.Month - 1].ToLower(),
            Rows = rows
        };
    }

    public async Task<bool> OwnsStudentAsync(string userId, int studentId)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return false;
        var groupId = g.Value.Id;
        return await _db.Students.AsNoTracking().AnyAsync(s => s.Id == studentId && s.GroupId == groupId);
    }

    public async Task SaveCommentAsync(int studentId, string? comment, bool take)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId);
        if (student is null) return;
        if (take) student.CuratorTakenAt ??= DateTime.UtcNow;
        else student.CuratorComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        await _db.SaveChangesAsync();
    }

    public async Task<CuratorAbsencesViewModel?> GetAbsencesAsync(string userId, string? month)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return null;
        var from = CurrentMonth().From;
        if (DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var picked)) from = picked;
        var to = from.AddMonths(1).AddDays(-1);
        var groupId = g.Value.Id;
        var rows = await _db.Attendances.AsNoTracking()
            .Where(a => a.Student.GroupId == groupId && a.Lesson.Date >= from && a.Lesson.Date <= to
                        && (a.Status == AttendanceStatus.Absent || a.Status == AttendanceStatus.ExcusedAbsent))
            .OrderByDescending(a => a.Lesson.Date)
            .Select(a => new
            {
                a.Id, a.StudentId, a.Student.User.LastName, a.Student.User.FirstName, a.Lesson.Date,
                Subject = a.Lesson.TeachingAssignment.Subject.Name, a.Status, a.Document
            }).ToListAsync();
        return new CuratorAbsencesViewModel
        {
            GroupName = g.Value.Name,
            Month = from.ToString("yyyy-MM"),
            MonthTitle = $"{AnalyticsService.MonthNames[from.Month - 1]} {from.Year}",
            Rows = rows.Select(a => new CuratorAbsenceRow(a.Id, a.StudentId, $"{a.LastName} {a.FirstName}", a.Date, a.Subject,
                a.Status == AttendanceStatus.ExcusedAbsent, a.Document)).ToList()
        };
    }

    // Справка переводит пропуск в уважительный, пустое поле возвращает обратно
    public async Task<bool> SaveDocumentAsync(string userId, int attendanceId, string? document)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return false;
        var groupId = g.Value.Id;
        var row = await _db.Attendances.FirstOrDefaultAsync(a => a.Id == attendanceId && a.Student.GroupId == groupId);
        if (row is null) return false;
        row.Document = string.IsNullOrWhiteSpace(document) ? null : document.Trim();
        row.Status = row.Document is null ? AttendanceStatus.Absent : AttendanceStatus.ExcusedAbsent;
        row.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }
}
