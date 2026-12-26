using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;

namespace StudentJournal.Services;

public record CardSubject(string Subject, string Teacher, List<int> Grades, decimal? Average, int AbsentHours, ControlType Control);
public record CardMark(DateOnly Date, string Subject, int Pair, AttendanceStatus Status, string? Document);

public class StudentCard
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public int GroupId { get; set; }
    public string Group { get; set; } = "";
    public string Curator { get; set; } = "не назначен";
    public string? CuratorUserId { get; set; }
    public decimal? Average { get; set; }
    public decimal? Attendance { get; set; }
    public int AbsentHours { get; set; }
    public int UnexcusedHours { get; set; }
    public decimal UnexcusedPercent { get; set; }
    public decimal Threshold { get; set; }
    public bool AtRisk { get; set; }
    public string Reason { get; set; } = "";
    public List<int> LastGrades { get; set; } = new();
    public string? Comment { get; set; }
    public bool Taken { get; set; }
    public List<CardSubject> Subjects { get; set; } = new();
    public List<CardMark> Marks { get; set; } = new();
}

/// <summary>Карточка студента для администратора и куратора.</summary>
public class StudentCardService
{
    private readonly AppDbContext _db;
    private readonly AnalyticsService _analytics;

    public StudentCardService(AppDbContext db, AnalyticsService analytics)
    {
        _db = db;
        _analytics = analytics;
    }

    public async Task<StudentCard?> GetAsync(int id)
    {
        var s = await _db.Students.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id, x.UserId, x.GroupId, GroupName = x.Group.Name, x.User.Email,
                x.User.LastName, x.User.FirstName, x.CuratorComment, x.CuratorTakenAt,
                CuratorUserId = x.Group.Curator == null ? null : x.Group.Curator.UserId,
                CLast = x.Group.Curator == null ? null : x.Group.Curator.User.LastName,
                CFirst = x.Group.Curator == null ? null : x.Group.Curator.User.FirstName,
                CMiddle = x.Group.Curator == null ? null : x.Group.Curator.User.MiddleName
            }).FirstOrDefaultAsync();
        if (s is null) return null;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearStart = AnalyticsService.AcademicYearStart(today);
        var (from, to) = CuratorService.CurrentMonth();
        var month = (await _analytics.GetStudentRowsAsync(new[] { s.GroupId }, from, to)).FirstOrDefault(r => r.Id == id);
        var settings = await _analytics.GetSettingsAsync();

        var grades = await _db.Grades.AsNoTracking().Where(g => g.StudentId == id && g.Lesson.Date >= yearStart)
            .Select(g => new { g.Value, g.Lesson.Date, g.Lesson.TeachingAssignment.SubjectId }).ToListAsync();
        var marks = await _db.Attendances.AsNoTracking().Where(a => a.StudentId == id && a.Lesson.Date >= yearStart)
            .Select(a => new
            {
                a.Status, a.Document, a.Lesson.Date, a.Lesson.PairNumber,
                a.Lesson.TeachingAssignment.SubjectId, Subject = a.Lesson.TeachingAssignment.Subject.Name
            }).ToListAsync();
        var load = await _db.TeachingAssignments.AsNoTracking().Where(a => a.GroupId == s.GroupId)
            .Select(a => new
            {
                a.SubjectId, Subject = a.Subject.Name, a.Subject.ControlType,
                a.Teacher.User.LastName, a.Teacher.User.FirstName, a.Teacher.User.MiddleName
            }).ToListAsync();

        var subjects = load.GroupBy(a => a.SubjectId).Select(g =>
        {
            var a = g.First();
            var values = grades.Where(x => x.SubjectId == g.Key).OrderBy(x => x.Date).Select(x => x.Value).ToList();
            var absent = marks.Count(m => m.SubjectId == g.Key && m.Status is AttendanceStatus.Absent or AttendanceStatus.ExcusedAbsent);
            return new CardSubject(a.Subject, AnalyticsService.ShortName(a.LastName, a.FirstName, a.MiddleName), values,
                values.Count == 0 ? null : Math.Round((decimal)values.Average(), 2), absent * 2, a.ControlType);
        }).OrderBy(x => x.Subject).ToList();

        var excused = marks.Count(m => m.Status == AttendanceStatus.ExcusedAbsent);
        var unexcused = marks.Count(m => m.Status == AttendanceStatus.Absent);

        return new StudentCard
        {
            Id = s.Id, UserId = s.UserId, Email = s.Email, GroupId = s.GroupId, Group = s.GroupName,
            Name = $"{s.LastName} {s.FirstName}",
            Curator = s.CLast is null ? "не назначен" : AnalyticsService.ShortName(s.CLast, s.CFirst!, s.CMiddle),
            CuratorUserId = s.CuratorUserId,
            Average = grades.Count == 0 ? null : Math.Round((decimal)grades.Average(x => x.Value), 2),
            Attendance = month?.AttendancePercent,
            AbsentHours = (excused + unexcused) * 2,
            UnexcusedHours = unexcused * 2,
            UnexcusedPercent = month?.AbsencePercent ?? 0,
            Threshold = settings.MaxAbsencePercent,
            AtRisk = month?.AtRisk ?? false,
            Reason = month?.Reason ?? "",
            LastGrades = grades.OrderByDescending(x => x.Date).Take(3).Select(x => x.Value).Reverse().ToList(),
            Comment = s.CuratorComment,
            Taken = s.CuratorTakenAt.HasValue,
            Subjects = subjects,
            Marks = marks.OrderByDescending(m => m.Date).ThenBy(m => m.PairNumber)
                .Select(m => new CardMark(m.Date, m.Subject, m.PairNumber, m.Status, m.Document)).ToList()
        };
    }
}
