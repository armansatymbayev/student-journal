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
    public CuratorService(AppDbContext db, AnalyticsService analytics) { _db = db; _analytics = analytics; }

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

    public async Task<CuratorGroupViewModel?> GetGroupAsync(string userId)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return null;
        var (from, to) = CurrentMonth();
        var rows = await _analytics.GetStudentRowsAsync(new[] { g.Value.Id }, from, to);

        var avgs = rows.Where(r => r.Average.HasValue).Select(r => r.Average!.Value).ToList();
        var atts = rows.Where(r => r.AttendancePercent.HasValue).Select(r => r.AttendancePercent!.Value).ToList();
        return new CuratorGroupViewModel
        {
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

    public async Task<CuratorStudentViewModel?> GetStudentAsync(string userId, int studentId)
    {
        var g = await FindGroupAsync(userId);
        if (g is null) return null;

        var inGroup = await _db.Students.AsNoTracking().AnyAsync(s => s.Id == studentId && s.GroupId == g.Value.Id);
        if (!inGroup) return null;

        var (from, to) = CurrentMonth();
        var yearStart = AnalyticsService.AcademicYearStart(DateOnly.FromDateTime(DateTime.Today));
        var all = await _analytics.GetStudentRowsAsync(new[] { g.Value.Id }, from, to);
        var row = all.First(r => r.Id == studentId);
        var settings = await _analytics.GetSettingsAsync();

        string reason = row.Reason switch
        {
            "Пропуски" => $"Причина: пропуски без уважительной причины — {row.AbsencePercent:0}% (порог {settings.MaxAbsencePercent:0}%).",
            "Низкий балл" => $"Причина: средний балл {row.Average:0.00} ниже порога {settings.MinAverageGrade:0.0}.",
            "Неуд. оценки" => $"Причина: неудовлетворительных оценок — {row.Unsatisfactory} (порог {settings.MaxUnsatisfactoryGrades}).",
            _ => ""
        };

        var assignments = await _db.TeachingAssignments.AsNoTracking().Where(a => a.GroupId == g.Value.Id)
            .Select(a => new
            {
                a.Id, Subject = a.Subject.Name,
                TLast = a.Teacher.User.LastName, TFirst = a.Teacher.User.FirstName, TMiddle = a.Teacher.User.MiddleName,
                HasExam = a.Lessons.Any(l => l.Type == LessonType.Exam)
            }).ToListAsync();
        var grades = await _db.Grades.AsNoTracking()
            .Where(x => x.StudentId == studentId && x.Lesson.Date >= yearStart)
            .OrderBy(x => x.Lesson.Date)
            .Select(x => new { x.Value, x.Lesson.TeachingAssignmentId }).ToListAsync();
        var absences = await _db.Attendances.AsNoTracking()
            .Where(x => x.StudentId == studentId && x.Lesson.Date >= yearStart && x.Status == AttendanceStatus.Absent)
            .Select(x => x.Lesson.TeachingAssignmentId).ToListAsync();

        var subjects = assignments.OrderBy(a => a.Subject).Select(a =>
        {
            var my = grades.Where(x => x.TeachingAssignmentId == a.Id).Select(x => x.Value).ToList();
            return new StudentSubjectRow(a.Subject, AnalyticsService.ShortName(a.TLast, a.TFirst, a.TMiddle), my,
                my.Count == 0 ? null : Math.Round((decimal)my.Average(), 2),
                absences.Count(x => x == a.Id) * 2, a.HasExam ? "Экзамен" : "Зачёт");
        }).ToList();

        return new CuratorStudentViewModel
        {
            StudentId = studentId,
            FullName = row.FullName,
            Subtitle = $"{g.Value.Name} · Студент · Ваша группа",
            Row = row,
            ReasonText = reason,
            Subjects = subjects
        };
    }
}
