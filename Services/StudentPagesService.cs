using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Данные страниц студента: оценки, посещаемость, расписание, профиль.</summary>
public class StudentPagesService
{
    private readonly AppDbContext _db;
    public StudentPagesService(AppDbContext db) => _db = db;

    private static readonly string[] DaysShort = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб" };
    private static readonly string[] DaysLong = { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота" };

    private record Me(int Id, int GroupId, string GroupName);

    private async Task<Me?> FindAsync(string userId) =>
        await _db.Students.AsNoTracking().Where(s => s.UserId == userId)
            .Select(s => new Me(s.Id, s.GroupId, s.Group.Name)).FirstOrDefaultAsync();

    private static decimal? Avg(IEnumerable<int> values)
    {
        var list = values.ToList();
        return list.Count == 0 ? null : Math.Round((decimal)list.Average(), 2);
    }

    private static string Plural(int n, string one, string few, string many)
    {
        var m100 = n % 100; var m10 = n % 10;
        if (m100 is >= 11 and <= 14) return many;
        return m10 == 1 ? one : m10 is >= 2 and <= 4 ? few : many;
    }

    private static string ControlName(bool hasExam) => hasExam ? "Экзамен" : "Зачёт";

    // ---------------------------------------------------------------- Оценки

    public async Task<StudentGradesViewModel?> GetGradesAsync(string userId, string? semester, string? control, string? q)
    {
        var me = await FindAsync(userId);
        if (me is null) return null;

        var assignments = await _db.TeachingAssignments.AsNoTracking()
            .Where(a => a.GroupId == me.GroupId)
            .Select(a => new
            {
                a.Id, a.Semester, a.SubjectId, Subject = a.Subject.Name,
                TLast = a.Teacher.User.LastName, TFirst = a.Teacher.User.FirstName, TMiddle = a.Teacher.User.MiddleName,
                HasExam = a.Lessons.Any(l => l.Type == LessonType.Exam)
            }).ToListAsync();

        var semesters = assignments.Select(a => a.Semester).Distinct().OrderBy(x => x).ToList();
        var currentSemester = semesters.Count == 0 ? 0 : semesters.Max();
        var selected = int.TryParse(semester, out var s) && semesters.Contains(s) ? s : currentSemester;

        var grades = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == me.Id)
            .Select(g => new { g.Value, g.Lesson.Date, g.Lesson.TeachingAssignmentId }).ToListAsync();
        var absences = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == me.Id && (a.Status == AttendanceStatus.Absent || a.Status == AttendanceStatus.ExcusedAbsent))
            .Select(a => new { a.Status, a.Lesson.TeachingAssignmentId }).ToListAsync();

        var query = (q ?? "").Trim();
        var rows = new List<SubjectGradeRow>();
        foreach (var a in assignments.Where(x => x.Semester == selected).OrderBy(x => x.Subject))
        {
            var ctrl = ControlName(a.HasExam);
            if (control == "exam" && !a.HasExam) continue;
            if (control == "credit" && a.HasExam) continue;
            if (query.Length > 0 && !a.Subject.Contains(query, StringComparison.CurrentCultureIgnoreCase)) continue;

            var my = grades.Where(g => g.TeachingAssignmentId == a.Id).OrderBy(g => g.Date).Select(g => g.Value).ToList();
            var abs = absences.Where(x => x.TeachingAssignmentId == a.Id).ToList();
            rows.Add(new SubjectGradeRow(
                a.SubjectId, a.Subject, AnalyticsService.ShortName(a.TLast, a.TFirst, a.TMiddle), my, Avg(my),
                abs.Count(x => x.Status == AttendanceStatus.Absent),
                abs.Count(x => x.Status == AttendanceStatus.ExcusedAbsent), ctrl));
        }

        var all = rows.SelectMany(r => r.Grades).ToList();
        return new StudentGradesViewModel
        {
            Subtitle = $"Группа {me.GroupName} · {selected} семестр",
            AverageGrade = Avg(all),
            SubjectCount = rows.Count,
            Unsatisfactory = all.Count(v => v == 2),
            Semester = selected.ToString(),
            Control = control ?? "",
            Query = query,
            Semesters = semesters.Select(x => new SelectOption(x.ToString(), $"{x} семестр")).ToList(),
            Controls = new()
            {
                new("", "Все виды контроля"), new("exam", "Экзамен"), new("credit", "Зачёт")
            },
            Rows = rows
        };
    }

    public async Task<StudentSubjectViewModel?> GetSubjectAsync(string userId, int subjectId)
    {
        var me = await FindAsync(userId);
        if (me is null) return null;

        var assignment = await _db.TeachingAssignments.AsNoTracking()
            .Where(a => a.GroupId == me.GroupId && a.SubjectId == subjectId)
            .OrderByDescending(a => a.Semester)
            .Select(a => new
            {
                a.Id, Subject = a.Subject.Name,
                TLast = a.Teacher.User.LastName, TFirst = a.Teacher.User.FirstName, TMiddle = a.Teacher.User.MiddleName
            }).FirstOrDefaultAsync();
        if (assignment is null) return null;

        var entries = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == me.Id && g.Lesson.TeachingAssignmentId == assignment.Id)
            .OrderByDescending(g => g.Lesson.Date).ThenByDescending(g => g.Lesson.PairNumber)
            .Select(g => new { g.Value, g.Comment, g.Lesson.Date, g.Lesson.Type, g.Lesson.Topic }).ToListAsync();

        var marks = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == me.Id && a.Lesson.TeachingAssignmentId == assignment.Id)
            .Select(a => a.Status).ToListAsync();

        return new StudentSubjectViewModel
        {
            SubjectId = subjectId,
            Subject = assignment.Subject,
            Subtitle = AnalyticsService.ShortName(assignment.TLast, assignment.TFirst, assignment.TMiddle),
            Average = Avg(entries.Select(e => e.Value)),
            Absences = marks.Count(m => m == AttendanceStatus.Absent),
            ExcusedAbsences = marks.Count(m => m == AttendanceStatus.ExcusedAbsent),
            Entries = entries.Select(e => new GradeEntryRow(
                e.Date.ToString("d MMMM", CultureInfo.CurrentCulture),
                StudentDashboardService.LessonTypeName(e.Type),
                e.Topic ?? "—", e.Value, e.Comment ?? "")).ToList()
        };
    }

    // ---------------------------------------------------------- Посещаемость

    public async Task<StudentAttendanceViewModel?> GetAttendanceAsync(string userId, string? month, int? subjectId, string? mark)
    {
        var me = await FindAsync(userId);
        if (me is null) return null;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearStart = AnalyticsService.AcademicYearStart(today);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        var monthStart = currentMonth;
        if (!string.IsNullOrEmpty(month) && DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var parsed)
            && parsed >= yearStart && parsed <= currentMonth)
            monthStart = parsed;
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var raw = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == me.Id && a.Lesson.Date >= monthStart && a.Lesson.Date <= monthEnd)
            .OrderByDescending(a => a.Lesson.Date).ThenBy(a => a.Lesson.PairNumber)
            .Select(a => new
            {
                a.Status, a.Lesson.Date, a.Lesson.PairNumber,
                SubjectId = a.Lesson.TeachingAssignment.SubjectId,
                Subject = a.Lesson.TeachingAssignment.Subject.Name
            }).ToListAsync();

        int total = raw.Count;
        int present = raw.Count(r => r.Status is AttendanceStatus.Present or AttendanceStatus.Late);

        var subjects = raw.GroupBy(r => r.SubjectId).Select(g => new SelectOption(g.Key.ToString(), g.First().Subject))
            .OrderBy(o => o.Label).ToList();
        subjects.Insert(0, new SelectOption("", "Все дисциплины"));

        var filtered = raw.Where(r => r.Status != AttendanceStatus.Present)
            .Where(r => subjectId == null || r.SubjectId == subjectId)
            .Where(r => string.IsNullOrEmpty(mark) || mark == r.Status.ToString())
            .ToList();

        (string Mark, string Tone) Describe(AttendanceStatus s) => s switch
        {
            AttendanceStatus.Absent => ("Н", "danger"),
            AttendanceStatus.ExcusedAbsent => ("Уваж.", "neutral"),
            AttendanceStatus.Late => ("Опоздал", "warning"),
            _ => ("Был", "success")
        };

        var months = new List<SelectOption>();
        for (var m = yearStart; m <= currentMonth; m = m.AddMonths(1))
            months.Add(new SelectOption(m.ToString("yyyy-MM"), AnalyticsService.MonthNames[m.Month - 1]));

        var label = AnalyticsService.MonthNames[monthStart.Month - 1];
        return new StudentAttendanceViewModel
        {
            Month = monthStart.ToString("yyyy-MM"),
            MonthLabel = label,
            MonthLower = label.ToLower(),
            Percent = total == 0 ? null : Math.Round(present * 100m / total, 1),
            Absences = raw.Count(r => r.Status == AttendanceStatus.Absent),
            ExcusedAbsences = raw.Count(r => r.Status == AttendanceStatus.ExcusedAbsent),
            Late = raw.Count(r => r.Status == AttendanceStatus.Late),
            SubjectId = subjectId,
            Mark = mark ?? "",
            Months = months,
            Subjects = subjects,
            Marks = new()
            {
                new("", "Все отметки"),
                new(nameof(AttendanceStatus.Absent), "Н"),
                new(nameof(AttendanceStatus.ExcusedAbsent), "Уважительная"),
                new(nameof(AttendanceStatus.Late), "Опоздал")
            },
            Rows = filtered.Select(r =>
            {
                var (m, tone) = Describe(r.Status);
                return new AbsenceRow(r.Date.ToString("d MMMM, ddd", CultureInfo.CurrentCulture), r.Subject,
                    $"{r.PairNumber} пара", m, tone,
                    r.Status == AttendanceStatus.ExcusedAbsent ? "Уважительная причина" : "");
            }).ToList()
        };
    }

    // ------------------------------------------------------------ Расписание

    public async Task<StudentScheduleViewModel?> GetScheduleAsync(string userId, int? week)
    {
        var me = await FindAsync(userId);
        if (me is null) return null;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var offset = Math.Clamp(week ?? 0, -20, 20);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)).AddDays(offset * 7);
        var saturday = monday.AddDays(5);

        var lessons = await _db.Lessons.AsNoTracking()
            .Where(l => l.TeachingAssignment.GroupId == me.GroupId && l.Date >= monday && l.Date <= saturday)
            .OrderBy(l => l.Date).ThenBy(l => l.PairNumber)
            .Select(l => new
            {
                l.Date, l.PairNumber, l.Type,
                Subject = l.TeachingAssignment.Subject.Name,
                TLast = l.TeachingAssignment.Teacher.User.LastName,
                TFirst = l.TeachingAssignment.Teacher.User.FirstName,
                TMiddle = l.TeachingAssignment.Teacher.User.MiddleName
            }).ToListAsync();

        var model = new StudentScheduleViewModel
        {
            Week = offset,
            WeekLabel = $"{monday:d MMMM} — {saturday:d MMMM}",
            Pairs = Enumerable.Range(1, 6).ToList(),
            PairTimes = StudentDashboardService.Bells.ToDictionary(
                b => b.Key, b => $"{b.Value.Start:HH\\:mm}–{b.Value.End:HH\\:mm}")
        };

        for (int i = 0; i < 6; i++)
        {
            var date = monday.AddDays(i);
            var day = new ScheduleDay
            {
                Short = $"{DaysShort[i]}, {date.Day}",
                Long = $"{DaysLong[i]}, {date:d MMMM}",
                IsToday = date == today
            };
            foreach (var l in lessons.Where(x => x.Date == date))
            {
                if (!day.ByPair.TryGetValue(l.PairNumber, out var list))
                    day.ByPair[l.PairNumber] = list = new List<ScheduleLesson>();
                list.Add(new ScheduleLesson(l.Subject,
                    $"{AnalyticsService.ShortName(l.TLast, l.TFirst, l.TMiddle)} · {StudentDashboardService.LessonTypeName(l.Type)}"));
            }
            model.Days.Add(day);
        }
        return model;
    }

    // --------------------------------------------------------------- Профиль

    public async Task<StudentProfileViewModel?> GetProfileAsync(string userId)
    {
        var s = await _db.Students.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new
            {
                x.User.LastName, x.User.FirstName, x.User.MiddleName, x.User.Email, x.RecordBookNumber,
                Group = x.Group.Name, x.Group.Specialty, x.Group.Course,
                CLast = x.Group.Curator == null ? null : x.Group.Curator.User.LastName,
                CFirst = x.Group.Curator == null ? null : x.Group.Curator.User.FirstName,
                CMiddle = x.Group.Curator == null ? null : x.Group.Curator.User.MiddleName
            }).FirstOrDefaultAsync();
        if (s is null) return null;

        return new StudentProfileViewModel
        {
            FullName = string.Join(' ', new[] { s.LastName, s.FirstName, s.MiddleName }.Where(p => !string.IsNullOrWhiteSpace(p))),
            Group = s.Group,
            Specialty = s.Specialty,
            Course = s.Course,
            Email = s.Email ?? "",
            RecordBook = string.IsNullOrWhiteSpace(s.RecordBookNumber) ? "—" : s.RecordBookNumber!,
            Curator = s.CLast == null ? "—" : AnalyticsService.ShortName(s.CLast, s.CFirst!, s.CMiddle)
        };
    }
}
