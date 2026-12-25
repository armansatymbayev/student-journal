using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Данные кабинета преподавателя: главная, журнал, ведомость, отчёты.</summary>
public class TeacherService
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;
    public TeacherService(AppDbContext db, ScheduleService schedule) { _db = db; _schedule = schedule; }

    public static readonly string[] StatusKeys = { "Present", "Absent", "ExcusedAbsent", "Late" };

    private Task<int?> TeacherIdAsync(string userId) =>
        _db.Teachers.AsNoTracking().Where(t => t.UserId == userId).Select(t => (int?)t.Id).FirstOrDefaultAsync();

    private static decimal? Avg(IEnumerable<int> v)
    {
        var l = v.ToList();
        return l.Count == 0 ? null : Math.Round((decimal)l.Average(), 2);
    }

    // ---------------------------------------------------------------- Главная

    public async Task<TeacherHomeViewModel?> GetHomeAsync(string userId)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return null;

        var first = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FirstName).FirstAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearStart = AnalyticsService.AcademicYearStart(today);

        var groups = await _db.TeachingAssignments.AsNoTracking()
            .Where(a => a.TeacherId == tid)
            .Select(a => new { a.GroupId, GroupName = a.Group.Name }).Distinct().ToListAsync();
        var groupIds = groups.Select(g => g.GroupId).ToList();

        var lessons = await _db.Lessons.AsNoTracking()
            .Where(l => l.TeachingAssignment.TeacherId == tid && l.Date == today)
            .OrderBy(l => l.PairNumber)
            .Select(l => new
            {
                l.Id, l.PairNumber,
                Subject = l.TeachingAssignment.Subject.Name,
                Group = l.TeachingAssignment.Group.Name,
                Filled = l.Attendances.Any()
            }).ToListAsync();

        var att = await _db.Attendances.AsNoTracking()
            .Where(a => groupIds.Contains(a.Student.GroupId) && a.Lesson.Date >= yearStart
                        && a.Lesson.TeachingAssignment.TeacherId == tid)
            .Select(a => new { a.Student.GroupId, a.Status }).ToListAsync();
        var grades = await _db.Grades.AsNoTracking()
            .Where(g => groupIds.Contains(g.Student.GroupId) && g.Lesson.Date >= yearStart
                        && g.Lesson.TeachingAssignment.TeacherId == tid)
            .Select(g => new { g.Student.GroupId, g.Value }).ToListAsync();
        var counts = await _db.Students.AsNoTracking().Where(s => groupIds.Contains(s.GroupId))
            .GroupBy(s => s.GroupId).Select(g => new { GroupId = g.Key, Count = g.Count() }).ToListAsync();

        var myGroups = groups.OrderBy(g => g.GroupName).Select(g =>
        {
            var a = att.Where(x => x.GroupId == g.GroupId).ToList();
            decimal? pct = a.Count == 0 ? null
                : Math.Round(a.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late) * 100m / a.Count, 1);
            return new TeacherGroupRow(g.GroupId, g.GroupName,
                counts.FirstOrDefault(c => c.GroupId == g.GroupId)?.Count ?? 0, pct,
                Avg(grades.Where(x => x.GroupId == g.GroupId).Select(x => x.Value)));
        }).ToList();

        var model = new TeacherHomeViewModel
        {
            Greeting = $"Добрый день, {first}",
            Subtitle = today.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture),
            Groups = groups.Count,
            Students = counts.Sum(c => c.Count),
            PairsToday = lessons.Count,
            Unfilled = lessons.Count(l => !l.Filled),
            MyGroups = myGroups,
            Today = lessons.Select(l =>
            {
                var (s, e) = StudentDashboardService.Bells.TryGetValue(l.PairNumber, out var b) ? b : (new TimeOnly(0, 0), new TimeOnly(0, 0));
                return new TeacherLessonRow(l.Id, $"{l.PairNumber} пара", $"{s:HH\\:mm}–{e:HH\\:mm}", l.Subject, l.Group, l.Filled);
            }).ToList()
        };
        return model;
    }

    // ----------------------------------------------------------------- Журнал

    public async Task<JournalViewModel?> GetJournalAsync(string userId, int? lessonId)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return null;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var options = await _db.Lessons.AsNoTracking()
            .Where(l => l.TeachingAssignment.TeacherId == tid && l.Date >= today.AddDays(-21) && l.Date <= today.AddDays(7))
            .OrderByDescending(l => l.Date).ThenBy(l => l.PairNumber)
            .Select(l => new
            {
                l.Id, l.Date, l.PairNumber,
                Subject = l.TeachingAssignment.Subject.Name,
                Group = l.TeachingAssignment.Group.Name
            }).ToListAsync();

        var model = new JournalViewModel
        {
            Lessons = options.Select(o => new SelectOption(o.Id.ToString(),
                $"{o.Date:d MMM} · {o.PairNumber} пара · {o.Group} · {o.Subject}")).ToList()
        };

        // По умолчанию — ближайшее сегодняшнее занятие, иначе самое свежее
        var selected = lessonId
            ?? options.FirstOrDefault(o => o.Date == today)?.Id
            ?? options.FirstOrDefault()?.Id;
        if (selected is null) return model;

        var lesson = await _db.Lessons.AsNoTracking()
            .Where(l => l.Id == selected && l.TeachingAssignment.TeacherId == tid)
            .Select(l => new
            {
                l.Id, l.Date, l.PairNumber, l.TeachingAssignment.GroupId,
                Subject = l.TeachingAssignment.Subject.Name,
                Group = l.TeachingAssignment.Group.Name
            }).FirstOrDefaultAsync();
        if (lesson is null) return null;

        var students = await _db.Students.AsNoTracking().Where(s => s.GroupId == lesson.GroupId)
            .OrderBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
            .Select(s => new { s.Id, s.User.LastName, s.User.FirstName }).ToListAsync();
        var marks = await _db.Attendances.AsNoTracking().Where(a => a.LessonId == lesson.Id)
            .ToDictionaryAsync(a => a.StudentId, a => a.Status);
        var grades = await _db.Grades.AsNoTracking().Where(g => g.LessonId == lesson.Id)
            .ToDictionaryAsync(g => g.StudentId, g => new { g.Value, g.Comment });

        model.LessonId = lesson.Id;
        model.Subtitle = $"{lesson.Subject} · {lesson.Group} · {lesson.PairNumber} пара, {lesson.Date:d MMMM}";
        model.Rows = students.Select(s =>
        {
            marks.TryGetValue(s.Id, out var st);
            grades.TryGetValue(s.Id, out var g);
            return new JournalRow
            {
                StudentId = s.Id,
                Name = $"{s.LastName} {s.FirstName}",
                Status = (marks.ContainsKey(s.Id) ? st : AttendanceStatus.Present).ToString(),
                Grade = g?.Value,
                Comment = g?.Comment
            };
        }).ToList();
        return model;
    }

    /// <summary>Сохраняет отметки и оценки занятия. false — занятие чужое или не найдено.</summary>
    public async Task<bool> SaveJournalAsync(string userId, JournalSaveInput input)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return false;

        var lesson = await _db.Lessons
            .Where(l => l.Id == input.LessonId && l.TeachingAssignment.TeacherId == tid)
            .Select(l => new { l.Id, l.TeachingAssignment.GroupId }).FirstOrDefaultAsync();
        if (lesson is null) return false;

        var groupStudents = await _db.Students.Where(s => s.GroupId == lesson.GroupId).Select(s => s.Id).ToListAsync();
        var allowed = groupStudents.ToHashSet();
        var attendances = await _db.Attendances.Where(a => a.LessonId == lesson.Id).ToListAsync();
        var gradeRows = await _db.Grades.Where(g => g.LessonId == lesson.Id).ToListAsync();

        foreach (var row in input.Rows.Where(r => allowed.Contains(r.StudentId)))
        {
            if (!Enum.TryParse<AttendanceStatus>(row.Status, out var status)) status = AttendanceStatus.Present;

            var att = attendances.FirstOrDefault(a => a.StudentId == row.StudentId);
            if (att is null)
                _db.Attendances.Add(new Attendance { LessonId = lesson.Id, StudentId = row.StudentId, Status = status });
            else if (att.Status != status)
            {
                att.Status = status;
                att.UpdatedAt = DateTime.UtcNow;
            }

            var grade = gradeRows.FirstOrDefault(g => g.StudentId == row.StudentId);
            var absent = status is AttendanceStatus.Absent or AttendanceStatus.ExcusedAbsent;
            if (row.Grade is >= 2 and <= 5 && !absent)
            {
                var comment = string.IsNullOrWhiteSpace(row.Comment) ? null : row.Comment.Trim();
                if (grade is null)
                    _db.Grades.Add(new Grade { LessonId = lesson.Id, StudentId = row.StudentId, Value = row.Grade.Value, Comment = comment });
                else
                {
                    grade.Value = row.Grade.Value;
                    grade.Comment = comment;
                    grade.UpdatedAt = DateTime.UtcNow;
                }
            }
            else if (grade is not null)
            {
                _db.Grades.Remove(grade);
            }
        }
        await _db.SaveChangesAsync();
        return true;
    }

    // --------------------------------------------------------------- Ведомость

    private async Task<List<SelectOption>> AssignmentOptionsAsync(int teacherId)
    {
        var list = await _db.TeachingAssignments.AsNoTracking()
            .Where(a => a.TeacherId == teacherId)
            .OrderBy(a => a.Group.Name).ThenBy(a => a.Subject.Name)
            .Select(a => new { a.Id, Group = a.Group.Name, Subject = a.Subject.Name }).ToListAsync();
        return list.Select(a => new SelectOption(a.Id.ToString(), $"{a.Group} · {a.Subject}")).ToList();
    }

    public async Task<StatementViewModel?> GetStatementAsync(string userId, int? assignmentId)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return null;

        var options = await AssignmentOptionsAsync(tid.Value);
        var model = new StatementViewModel { Assignments = options };
        var selected = assignmentId ?? (options.Count > 0 ? int.Parse(options[0].Value) : (int?)null);
        if (selected is null) return model;

        var a = await _db.TeachingAssignments.AsNoTracking()
            .Where(x => x.Id == selected && x.TeacherId == tid)
            .Select(x => new { x.Id, x.GroupId, Group = x.Group.Name, Subject = x.Subject.Name, x.Semester }).FirstOrDefaultAsync();
        if (a is null) return null;

        var students = await _db.Students.AsNoTracking().Where(s => s.GroupId == a.GroupId)
            .OrderBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
            .Select(s => new { s.Id, s.User.LastName, s.User.FirstName }).ToListAsync();
        var grades = await _db.Grades.AsNoTracking().Where(g => g.Lesson.TeachingAssignmentId == a.Id)
            .OrderBy(g => g.Lesson.Date).Select(g => new { g.StudentId, g.Value }).ToListAsync();
        var att = await _db.Attendances.AsNoTracking().Where(x => x.Lesson.TeachingAssignmentId == a.Id)
            .Select(x => new { x.StudentId, x.Status }).ToListAsync();

        model.AssignmentId = a.Id;
        model.Subtitle = $"{a.Subject} · {a.Group} · {a.Semester} семестр";
        model.GroupAverage = Avg(grades.Select(g => g.Value));
        model.GroupAttendance = att.Count == 0 ? null
            : Math.Round(att.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late) * 100m / att.Count, 1);
        model.Unsatisfactory = grades.Count(g => g.Value == 2);
        model.Rows = students.Select(s =>
        {
            var my = grades.Where(g => g.StudentId == s.Id).Select(g => g.Value).ToList();
            var avg = Avg(my);
            var (result, tone) = avg switch
            {
                null => ("—", "neutral"),
                >= 4.5m => ("Отлично", "success"),
                >= 3.5m => ("Хорошо", "primary"),
                >= 2.5m => ("Удовл.", "warning"),
                _ => ("Неудовл.", "danger")
            };
            var abs = att.Count(x => x.StudentId == s.Id && x.Status is AttendanceStatus.Absent or AttendanceStatus.ExcusedAbsent);
            return new StatementRow($"{s.LastName} {s.FirstName}", my, avg, abs, result, tone);
        }).ToList();
        return model;
    }

    // -------------------------------------------------------------- Расписание

    public async Task<StudentScheduleViewModel?> GetScheduleAsync(string userId, int? week)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return null;
        return await _schedule.BuildAsync(_db.Lessons.Where(l => l.TeachingAssignment.TeacherId == tid), week, true);
    }

    // ------------------------------------------------------------------ Отчёты

    public async Task<ReportsViewModel?> GetReportsAsync(string userId, string? type, int? assignmentId)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return null;
        var options = await AssignmentOptionsAsync(tid.Value);
        return new ReportsViewModel
        {
            Type = type is "attendance" or "journal" ? type : "grades",
            AssignmentId = assignmentId ?? (options.Count > 0 ? int.Parse(options[0].Value) : 0),
            Assignments = options,
            Types = new()
            {
                new("grades", "Ведомость успеваемости группы"),
                new("attendance", "Посещаемость за период"),
                new("journal", "Журнал занятий")
            }
        };
    }

    /// <summary>CSV с разделителем «;» и BOM, чтобы Excel открыл русский текст правильно.</summary>
    public async Task<ReportTable?> BuildReportAsync(string userId, string type, int assignmentId)
    {
        var tid = await TeacherIdAsync(userId);
        if (tid is null) return null;
        var a = await _db.TeachingAssignments.AsNoTracking()
            .Where(x => x.Id == assignmentId && x.TeacherId == tid)
            .Select(x => new { x.Id, x.GroupId, Group = x.Group.Name, Subject = x.Subject.Name }).FirstOrDefaultAsync();
        if (a is null) return null;

        var headers = Array.Empty<string>();
        var rows = new List<string[]>();
        void Line(params string?[] cells) => rows.Add(cells.Select(c => c ?? "").ToArray());
        string title;

        var students = await _db.Students.AsNoTracking().Where(s => s.GroupId == a.GroupId)
            .OrderBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
            .Select(s => new { s.Id, s.User.LastName, s.User.FirstName }).ToListAsync();

        if (type == "journal")
        {
            title = "Журнал занятий";
            headers = new[] { "Дата", "Пара", "Тип", "Тема", "Студент", "Отметка", "Оценка" };
            var lessons = await _db.Lessons.AsNoTracking().Where(l => l.TeachingAssignmentId == a.Id)
                .OrderBy(l => l.Date).ThenBy(l => l.PairNumber)
                .Select(l => new
                {
                    l.Date, l.PairNumber, l.Type, l.Topic,
                    Att = l.Attendances.Select(x => new { x.StudentId, x.Status }).ToList(),
                    Gr = l.Grades.Select(x => new { x.StudentId, x.Value }).ToList()
                }).ToListAsync();
            foreach (var l in lessons)
                foreach (var s in students)
                {
                    var m = l.Att.FirstOrDefault(x => x.StudentId == s.Id);
                    var g = l.Gr.FirstOrDefault(x => x.StudentId == s.Id);
                    Line(l.Date.ToString("dd.MM.yyyy"), l.PairNumber.ToString(), StudentDashboardService.LessonTypeName(l.Type),
                        l.Topic, $"{s.LastName} {s.FirstName}", m is null ? "" : MarkName(m.Status), g?.Value.ToString());
                }
        }
        else if (type == "attendance")
        {
            title = "Посещаемость";
            headers = new[] { "Студент", "Всего пар", "Был", "Н", "Уваж.", "Опоздал", "Посещаемость, %" };
            var att = await _db.Attendances.AsNoTracking().Where(x => x.Lesson.TeachingAssignmentId == a.Id)
                .Select(x => new { x.StudentId, x.Status }).ToListAsync();
            foreach (var s in students)
            {
                var my = att.Where(x => x.StudentId == s.Id).ToList();
                var present = my.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late);
                Line($"{s.LastName} {s.FirstName}", my.Count.ToString(),
                    my.Count(x => x.Status == AttendanceStatus.Present).ToString(),
                    my.Count(x => x.Status == AttendanceStatus.Absent).ToString(),
                    my.Count(x => x.Status == AttendanceStatus.ExcusedAbsent).ToString(),
                    my.Count(x => x.Status == AttendanceStatus.Late).ToString(),
                    my.Count == 0 ? "" : (present * 100m / my.Count).ToString("0.0", CultureInfo.CurrentCulture));
            }
        }
        else
        {
            title = "Ведомость успеваемости";
            headers = new[] { "Студент", "Оценки", "Средний балл" };
            var grades = await _db.Grades.AsNoTracking().Where(g => g.Lesson.TeachingAssignmentId == a.Id)
                .OrderBy(g => g.Lesson.Date).Select(g => new { g.StudentId, g.Value }).ToListAsync();
            foreach (var s in students)
            {
                var my = grades.Where(g => g.StudentId == s.Id).Select(g => g.Value).ToList();
                Line($"{s.LastName} {s.FirstName}", string.Join(' ', my), Avg(my)?.ToString("0.00", CultureInfo.CurrentCulture));
            }
        }

        return new ReportTable(title, $"{a.Group} · {a.Subject}", $"{type}-{a.Group}.csv", headers, rows);
    }

    private static string MarkName(AttendanceStatus s) => s switch
    {
        AttendanceStatus.Present => "Был",
        AttendanceStatus.Absent => "Н",
        AttendanceStatus.ExcusedAbsent => "Уваж.",
        AttendanceStatus.Late => "Опоздал",
        _ => ""
    };
}
