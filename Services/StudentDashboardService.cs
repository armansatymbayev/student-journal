using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Данные для главной страницы студента.</summary>
public class StudentDashboardService
{
    private readonly AppDbContext _db;
    public StudentDashboardService(AppDbContext db) => _db = db;

    /// <summary>Сетка звонков колледжа: номер пары → время.</summary>
    public static readonly Dictionary<int, (TimeOnly Start, TimeOnly End)> Bells = new()
    {
        [1] = (new(8, 30), new(10, 0)),
        [2] = (new(10, 10), new(11, 40)),
        [3] = (new(12, 20), new(13, 50)),
        [4] = (new(14, 0), new(15, 30)),
        [5] = (new(15, 40), new(17, 10)),
        [6] = (new(17, 20), new(18, 50)),
    };

    private static readonly string[] MonthsDative =
        { "январю", "февралю", "марту", "апрелю", "маю", "июню", "июлю", "августу", "сентябрю", "октябрю", "ноябрю", "декабрю" };
    private static readonly string[] MonthsShort =
        { "Янв", "Фев", "Мар", "Апр", "Май", "Июн", "Июл", "Авг", "Сен", "Окт", "Ноя", "Дек" };

    public static string LessonTypeName(LessonType t) => t switch
    {
        LessonType.Lecture => "Лекция",
        LessonType.Practice => "Практика",
        LessonType.Lab => "Лабораторная",
        LessonType.Test => "Контрольная",
        LessonType.Exam => "Экзамен",
        _ => ""
    };

    public async Task<StudentHomeViewModel?> GetHomeAsync(string userId, string? period)
    {
        var student = await _db.Students.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new { s.Id, s.GroupId, GroupName = s.Group.Name, s.User.FirstName })
            .FirstOrDefaultAsync();
        if (student is null) return null;

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var yearStart = AnalyticsService.AcademicYearStart(today);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var prevMonthStart = monthStart.AddMonths(-1);
        var settings = await _db.RiskSettings.AsNoTracking().FirstAsync();

        // Все оценки и посещаемость студента за учебный год
        var myGrades = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == student.Id && g.Lesson.Date >= yearStart)
            .Select(g => new { g.Value, g.Lesson.Date }).ToListAsync();
        var myAtt = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == student.Id && a.Lesson.Date >= prevMonthStart)
            .Select(a => new { a.Status, a.Lesson.Date }).ToListAsync();

        decimal? Avg(IEnumerable<int> v) { var l = v.ToList(); return l.Count == 0 ? null : Math.Round((decimal)l.Average(), 2); }

        var avgMonth = Avg(myGrades.Where(g => g.Date >= monthStart).Select(g => g.Value));
        var avgPrev = Avg(myGrades.Where(g => g.Date >= prevMonthStart && g.Date < monthStart).Select(g => g.Value));
        var monthAtt = myAtt.Where(a => a.Date >= monthStart).ToList();
        decimal? attPercent = monthAtt.Count == 0 ? null
            : Math.Round(monthAtt.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late) * 100m / monthAtt.Count, 1);

        // ---------- Пары на сегодня ----------
        var lessons = await _db.Lessons.AsNoTracking()
            .Where(l => l.Date == today && l.TeachingAssignment.GroupId == student.GroupId)
            .OrderBy(l => l.PairNumber)
            .Select(l => new
            {
                l.PairNumber, l.Type, l.Topic, l.Room,
                Subject = l.TeachingAssignment.Subject.Name,
                TLast = l.TeachingAssignment.Teacher.User.LastName,
                TFirst = l.TeachingAssignment.Teacher.User.FirstName,
                TMiddle = l.TeachingAssignment.Teacher.User.MiddleName,
                Mark = l.Attendances.Where(a => a.StudentId == student.Id).Select(a => (AttendanceStatus?)a.Status).FirstOrDefault()
            }).ToListAsync();

        var nowTime = TimeOnly.FromDateTime(now);
        var todayLessons = lessons.Select(l =>
        {
            var (start, end) = Bells.TryGetValue(l.PairNumber, out var b) ? b : (new TimeOnly(0, 0), new TimeOnly(0, 0));
            string status, tone;
            if (nowTime < start) { status = "–"; tone = "neutral"; }
            else if (nowTime <= end) { status = "Идёт сейчас"; tone = "primary"; }
            else (status, tone) = l.Mark switch
            {
                AttendanceStatus.Present => ("Был", "success"),
                AttendanceStatus.Late => ("Опоздал", "warning"),
                AttendanceStatus.Absent => ("Н", "danger"),
                AttendanceStatus.ExcusedAbsent => ("Уваж.", "neutral"),
                _ => ("–", "neutral")
            };
            var meta = $"{AnalyticsService.ShortName(l.TLast, l.TFirst, l.TMiddle)} · {LessonTypeName(l.Type)}" + (string.IsNullOrEmpty(l.Room) ? "" : $" · ауд. {l.Room}");
            return new TodayLesson($"{l.PairNumber} пара", $"{start:HH\\:mm}–{end:HH\\:mm}", l.Subject, meta, status, tone);
        }).ToList();

        // ---------- Последние оценки ----------
        var recent = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == student.Id)
            .OrderByDescending(g => g.Lesson.Date).ThenByDescending(g => g.Lesson.PairNumber)
            .Take(5)
            .Select(g => new { g.Value, g.Lesson.Date, g.Lesson.Type, g.Lesson.Topic, Subject = g.Lesson.TeachingAssignment.Subject.Name })
            .ToListAsync();
        var recentGrades = recent.Select(g => new RecentGrade(
            g.Value, g.Subject,
            string.IsNullOrWhiteSpace(g.Topic) ? LessonTypeName(g.Type) : $"{LessonTypeName(g.Type)} · {g.Topic}",
            g.Date.ToString("d MMMM"))).ToList();

        // ---------- Динамика среднего балла: студент и группа ----------
        var groupGrades = await _db.Grades.AsNoTracking()
            .Where(g => g.Student.GroupId == student.GroupId && g.Lesson.Date >= yearStart)
            .Select(g => new { g.Value, g.Lesson.Date }).ToListAsync();

        var byMonths = period == "months";
        var points = new List<ChartPoint>();
        if (byMonths)
        {
            for (var m = yearStart; m <= monthStart; m = m.AddMonths(1))
            {
                var to = m.AddMonths(1);
                points.Add(new ChartPoint(MonthsShort[m.Month - 1],
                    Avg(myGrades.Where(g => g.Date >= m && g.Date < to).Select(g => g.Value)),
                    Avg(groupGrades.Where(g => g.Date >= m && g.Date < to).Select(g => g.Value))));
            }
        }
        else
        {
            int currentWeek = (today.DayNumber - yearStart.DayNumber) / 7;
            int firstWeek = Math.Max(0, currentWeek - 11); // последние 12 недель
            for (int w = firstWeek; w <= currentWeek; w++)
            {
                var from = yearStart.AddDays(w * 7); var to = from.AddDays(7);
                points.Add(new ChartPoint($"{w + 1} нед",
                    Avg(myGrades.Where(g => g.Date >= from && g.Date < to).Select(g => g.Value)),
                    Avg(groupGrades.Where(g => g.Date >= from && g.Date < to).Select(g => g.Value))));
            }
        }

        var greeting = now.Hour switch { >= 5 and < 12 => "Доброе утро", >= 12 and < 18 => "Добрый день", >= 18 and < 23 => "Добрый вечер", _ => "Доброй ночи" };

        return new StudentHomeViewModel
        {
            StudentId = student.Id,
            Greeting = $"{greeting}, {student.FirstName}",
            Subtitle = $"{student.GroupName} · {AnalyticsService.MonthNames[today.Month - 1]} {today.Year}",
            MonthLower = AnalyticsService.MonthNames[today.Month - 1].ToLower(),
            AverageGrade = avgMonth,
            AverageDelta = avgMonth.HasValue && avgPrev.HasValue ? avgMonth - avgPrev : null,
            PrevMonthDative = MonthsDative[prevMonthStart.Month - 1],
            AttendancePercent = attPercent,
            Absences = monthAtt.Count(a => a.Status is AttendanceStatus.Absent or AttendanceStatus.ExcusedAbsent),
            ExcusedAbsences = monthAtt.Count(a => a.Status == AttendanceStatus.ExcusedAbsent),
            TodayLessons = todayLessons,
            RecentGrades = recentGrades,
            Period = byMonths ? "months" : "weeks",
            Points = points,
            Threshold = settings.MinAverageGrade
        };
    }
}
