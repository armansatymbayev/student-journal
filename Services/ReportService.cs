using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Отчёты администратора и преподавателя: параметры, превью и таблица для выгрузки.</summary>
public class ReportService
{
    private readonly AppDbContext _db;
    private readonly AnalyticsService _analytics;

    public ReportService(AppDbContext db, AnalyticsService analytics)
    {
        _db = db;
        _analytics = analytics;
    }

    private static readonly ReportType[] AdminTypes =
    {
        new("grades", "Ведомость успеваемости группы", "Оценки и средний балл по дисциплинам"),
        new("attendance", "Посещаемость за период", "Пропуски по студентам и причинам"),
        new("risk", "Студенты в зоне риска", "Список с причинами попадания"),
        new("college", "Сводка по колледжу", "Показатели всех групп"),
        new("load", "Нагрузка преподавателей", "Часы по дисциплинам и группам")
    };

    private static readonly ReportType[] TeacherTypes =
    {
        new("grades", "Ведомость успеваемости группы", "Оценки и средний балл по дисциплинам"),
        new("attendance", "Посещаемость за период", "Пропуски по студентам и причинам"),
        new("journal", "Журнал занятий", "Отметки и оценки за период")
    };

    /// <param name="teacherId">null — отчёты администратора по всему колледжу.</param>
    public async Task<ReportPage> BuildAsync(ReportQuery q, int? teacherId)
    {
        var types = teacherId is null ? AdminTypes : TeacherTypes;
        var type = types.Any(t => t.Key == q.Type) ? q.Type! : types[0].Key;

        var load = await _db.TeachingAssignments.AsNoTracking()
            .Where(a => teacherId == null || a.TeacherId == teacherId)
            .Select(a => new { a.GroupId, Group = a.Group.Name, a.SubjectId, Subject = a.Subject.Name })
            .ToListAsync();
        var groups = teacherId is null
            ? (await _db.Groups.AsNoTracking().Select(g => new { g.Id, g.Name }).ToListAsync()).Select(g => (g.Id, g.Name)).ToList()
            : load.Select(a => (Id: a.GroupId, Name: a.Group)).Distinct().ToList();
        groups = groups.OrderBy(g => g.Name).ToList();

        var groupId = groups.Any(g => g.Id == q.GroupId) ? q.GroupId!.Value : groups.Select(g => g.Id).FirstOrDefault();
        var subjects = load.Where(a => a.GroupId == groupId).Select(a => (Id: a.SubjectId, Name: a.Subject)).Distinct()
            .OrderBy(s => s.Name).ToList();
        int? subjectId = subjects.Any(s => s.Id == q.SubjectId) ? q.SubjectId : null;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = q.From ?? AnalyticsService.AcademicYearStart(today);
        var to = q.To ?? today;
        if (to < from) (from, to) = (to, from);

        var page = new ReportPage
        {
            Types = types.ToList(),
            Type = type,
            Groups = groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList(),
            Subjects = subjects.Select(s => new SelectOption(s.Id.ToString(), s.Name)).ToList(),
            GroupId = groupId,
            SubjectId = subjectId,
            From = from,
            To = to
        };

        var groupName = groups.FirstOrDefault(g => g.Id == groupId).Name ?? "";
        var period = $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}";
        var title = types.First(t => t.Key == type).Title;
        var rows = new List<string[]>();
        void Line(params string?[] cells) => rows.Add(cells.Select(c => c ?? "").ToArray());
        string[] headers;
        var subtitle = $"{groupName} · {period}";

        if (type == "risk")
        {
            headers = new[] { "Студент", "Группа", "Пропуски, %", "Ср. балл", "Неуд.", "Причина" };
            foreach (var r in (await _analytics.GetStudentRowsAsync(null, from, to, usePeriod: false)).Where(r => r.AtRisk).OrderByDescending(r => r.AbsencePercent))
                Line(r.FullName, r.Group, r.AbsencePercent.ToString("0.0"), Ui.Num(r.Average), r.Unsatisfactory.ToString(), r.Reason);
            subtitle = period;
        }
        else if (type == "college")
        {
            headers = new[] { "Группа", "Студентов", "Ср. балл", "Посещаемость, %", "В зоне риска" };
            var all = await _analytics.GetStudentRowsAsync(null, from, to);
            foreach (var g in groups)
            {
                var r = all.Where(x => x.GroupId == g.Id).ToList();
                var avg = r.Where(x => x.Average.HasValue).Select(x => x.Average!.Value).ToList();
                var att = r.Where(x => x.AttendancePercent.HasValue).Select(x => x.AttendancePercent!.Value).ToList();
                Line(g.Name, r.Count.ToString(), avg.Count == 0 ? "" : avg.Average().ToString("0.00"),
                    att.Count == 0 ? "" : att.Average().ToString("0.0"), r.Count(x => x.AtRisk).ToString());
            }
            subtitle = period;
        }
        else if (type == "load")
        {
            headers = new[] { "Преподаватель", "Дисциплина", "Группа", "Вид занятий", "Часы" };
            var all = await _db.TeachingAssignments.AsNoTracking()
                .Select(a => new
                {
                    a.Teacher.User.LastName, a.Teacher.User.FirstName, a.Teacher.User.MiddleName,
                    Subject = a.Subject.Name, Group = a.Group.Name, a.LoadType, a.Hours
                }).ToListAsync();
            foreach (var a in all.OrderBy(a => a.LastName).ThenBy(a => a.Subject))
                Line(AnalyticsService.ShortName(a.LastName, a.FirstName, a.MiddleName), a.Subject, a.Group,
                    Ui.LessonName(a.LoadType), a.Hours?.ToString());
            subtitle = "Текущая нагрузка";
        }
        else
        {
            var students = await _db.Students.AsNoTracking().Where(s => s.GroupId == groupId)
                .OrderBy(s => s.User.LastName).ThenBy(s => s.User.FirstName)
                .Select(s => new { s.Id, s.User.LastName, s.User.FirstName }).ToListAsync();
            var lessons = await _db.Lessons.AsNoTracking()
                .Where(l => l.TeachingAssignment.GroupId == groupId && l.Date >= from && l.Date <= to
                    && (teacherId == null || l.TeachingAssignment.TeacherId == teacherId)
                    && (subjectId == null || l.TeachingAssignment.SubjectId == subjectId))
                .OrderBy(l => l.Date).ThenBy(l => l.PairNumber)
                .Select(l => new
                {
                    l.Date, l.PairNumber, l.Type, l.Topic, l.TeachingAssignment.SubjectId,
                    Subject = l.TeachingAssignment.Subject.Name,
                    Att = l.Attendances.Select(x => new { x.StudentId, x.Status }).ToList(),
                    Gr = l.Grades.Select(x => new { x.StudentId, x.Value }).ToList()
                }).ToListAsync();

            if (type == "journal")
            {
                headers = new[] { "Дата", "Пара", "Дисциплина", "Тип", "Тема", "Студент", "Отметка", "Оценка" };
                foreach (var l in lessons)
                    foreach (var s in students)
                    {
                        var m = l.Att.FirstOrDefault(x => x.StudentId == s.Id);
                        var g = l.Gr.FirstOrDefault(x => x.StudentId == s.Id);
                        if (m is null && g is null) continue;
                        Line(l.Date.ToString("dd.MM.yyyy"), l.PairNumber.ToString(), l.Subject, Ui.LessonName(l.Type), l.Topic,
                            $"{s.LastName} {s.FirstName}", m is null ? "" : MarkName(m.Status), g?.Value.ToString());
                    }
            }
            else if (type == "attendance")
            {
                headers = new[] { "Студент", "Всего пар", "Был", "Н", "Уваж.", "Опоздал", "Посещаемость, %" };
                var marks = lessons.SelectMany(l => l.Att).ToList();
                foreach (var s in students)
                {
                    var my = marks.Where(x => x.StudentId == s.Id).ToList();
                    int C(AttendanceStatus st) => my.Count(x => x.Status == st);
                    var present = C(AttendanceStatus.Present) + C(AttendanceStatus.Late);
                    Line($"{s.LastName} {s.FirstName}", my.Count.ToString(), C(AttendanceStatus.Present).ToString(),
                        C(AttendanceStatus.Absent).ToString(), C(AttendanceStatus.ExcusedAbsent).ToString(),
                        C(AttendanceStatus.Late).ToString(), my.Count == 0 ? "" : (present * 100m / my.Count).ToString("0.0"));
                }
            }
            else
            {
                var columns = subjects.Where(s => subjectId == null || s.Id == subjectId).ToList();
                headers = new[] { "Студент" }.Concat(columns.Select(c => c.Name)).Append("Средний балл").ToArray();
                foreach (var s in students)
                {
                    var all = new List<int>();
                    var cells = columns.Select(c =>
                    {
                        var values = lessons.Where(l => l.SubjectId == c.Id).SelectMany(l => l.Gr)
                            .Where(g => g.StudentId == s.Id).Select(g => g.Value).ToList();
                        all.AddRange(values);
                        return string.Join(' ', values);
                    }).ToList();
                    Line(new[] { $"{s.LastName} {s.FirstName}" }.Concat(cells)
                        .Append(all.Count == 0 ? "" : all.Average().ToString("0.00")).ToArray());
                }
            }
        }

        page.Table = new ReportTable(title, subtitle, $"{type}-{today:yyyy-MM-dd}.csv", headers, rows);
        return page;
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
