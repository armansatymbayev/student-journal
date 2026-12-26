using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>
/// Расчёт показателей: средний балл, посещаемость, студенты в зоне риска.
/// Студент в зоне риска, если за период нарушен хотя бы один порог из RiskSettings.
/// </summary>
public class AnalyticsService
{
    private readonly AppDbContext _db;
    public AnalyticsService(AppDbContext db) => _db = db;

    public static readonly string[] MonthNames =
        { "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь", "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь" };

    public static DateOnly AcademicYearStart(DateOnly today) =>
        new(today.Month >= 9 ? today.Year : today.Year - 1, 9, 1);

    /// <summary>
    /// Начало периода, за который определяется зона риска. Период заканчивается датой <paramref name="to"/>:
    /// месяц — как выбран на странице, семестр — с 1 сентября или 1 января, учебный год — с 1 сентября.
    /// </summary>
    public static DateOnly RiskFrom(RiskSettings r, DateOnly from, DateOnly to) => r.Period switch
    {
        RiskPeriod.Semester => new DateOnly(to.Year, to.Month >= 9 ? 9 : 1, 1),
        RiskPeriod.Year => AcademicYearStart(to),
        _ => from
    };

    private record AttRow(int StudentId, DateOnly Date, AttendanceStatus Status);
    private record GradeRow(int StudentId, DateOnly Date, int Value);

    private sealed class StudentStats
    {
        public int Total, Present, Absent, Excused;
        public List<int> Grades = new();
        public decimal? Avg => Grades.Count == 0 ? null : Math.Round((decimal)Grades.Average(), 2);
        public decimal? AttendancePercent => Total == 0 ? null : Math.Round(Present * 100m / Total, 1);
    }

    private static bool IsAtRisk(StudentStats s, RiskSettings r) =>
        (s.Total > 0 && s.Absent * 100m / s.Total > r.MaxAbsencePercent)
        || (s.Grades.Count > 0 && (decimal)s.Grades.Average() < r.MinAverageGrade)
        || s.Grades.Count(g => g == 2) > r.MaxUnsatisfactoryGrades;

    private static bool IsPresent(AttendanceStatus s) => s is AttendanceStatus.Present or AttendanceStatus.Late;

    /// <summary>Дисциплины, по которым у студента пропуски выше порога или средний балл ниже порога.</summary>
    public async Task<Dictionary<int, List<string>>> ProblemSubjectsAsync(IReadOnlyCollection<int> studentIds, DateOnly from, DateOnly to)
    {
        var settings = await GetSettingsAsync();
        var ids = studentIds.ToList();
        var att = await _db.Attendances.AsNoTracking()
            .Where(a => ids.Contains(a.StudentId) && a.Lesson.Date >= from && a.Lesson.Date <= to)
            .Select(a => new { a.StudentId, a.Status, Subject = a.Lesson.TeachingAssignment.Subject.Name }).ToListAsync();
        var grades = await _db.Grades.AsNoTracking()
            .Where(g => ids.Contains(g.StudentId) && g.Lesson.Date >= from && g.Lesson.Date <= to)
            .Select(g => new { g.StudentId, g.Value, Subject = g.Lesson.TeachingAssignment.Subject.Name }).ToListAsync();

        var absent = att.GroupBy(a => (a.StudentId, a.Subject))
            .Where(g => g.Count(x => x.Status == AttendanceStatus.Absent) * 100m / g.Count() > settings.MaxAbsencePercent)
            .Select(g => g.Key);
        var low = grades.GroupBy(g => (g.StudentId, g.Subject))
            .Where(g => (decimal)g.Average(x => x.Value) < settings.MinAverageGrade)
            .Select(g => g.Key);

        return absent.Union(low).GroupBy(k => k.StudentId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Subject).OrderBy(x => x).ToList());
    }

    /// <summary>Кто окажется в зоне риска за текущий месяц при заданных порогах.</summary>
    public async Task<HashSet<int>> RiskIdsAsync(RiskSettings settings)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var month = new DateOnly(today.Year, today.Month, 1);
        var end = month.AddMonths(1).AddDays(-1);
        var stats = await LoadStatsAsync(RiskFrom(settings, month, end), end, null);
        return stats.Where(s => IsAtRisk(s.Value, settings)).Select(s => s.Key).ToHashSet();
    }

    /// <summary>Количество студентов в зоне риска за текущий месяц (для бейджа в сайдбаре).</summary>
    public async Task<int> GetRiskCountAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var month = new DateOnly(today.Year, today.Month, 1);
        var settings = await _db.RiskSettings.AsNoTracking().FirstAsync();
        var end = month.AddMonths(1).AddDays(-1);
        var stats = await LoadStatsAsync(RiskFrom(settings, month, end), end, null);
        return stats.Values.Count(s => IsAtRisk(s, settings));
    }

    private async Task<Dictionary<int, StudentStats>> LoadStatsAsync(DateOnly from, DateOnly to, HashSet<int>? studentIds)
    {
        var att = await _db.Attendances.AsNoTracking()
            .Where(a => a.Lesson.Date >= from && a.Lesson.Date <= to)
            .Select(a => new AttRow(a.StudentId, a.Lesson.Date, a.Status)).ToListAsync();
        var grades = await _db.Grades.AsNoTracking()
            .Where(g => g.Lesson.Date >= from && g.Lesson.Date <= to)
            .Select(g => new GradeRow(g.StudentId, g.Lesson.Date, g.Value)).ToListAsync();

        var result = new Dictionary<int, StudentStats>();
        StudentStats Get(int id) => result.TryGetValue(id, out var s) ? s : result[id] = new StudentStats();

        foreach (var a in att)
        {
            if (studentIds != null && !studentIds.Contains(a.StudentId)) continue;
            var s = Get(a.StudentId);
            s.Total++;
            if (IsPresent(a.Status)) s.Present++;
            if (a.Status == AttendanceStatus.Absent) s.Absent++;
            if (a.Status == AttendanceStatus.ExcusedAbsent) s.Excused++;
        }
        foreach (var g in grades)
        {
            if (studentIds != null && !studentIds.Contains(g.StudentId)) continue;
            Get(g.StudentId).Grades.Add(g.Value);
        }
        return result;
    }

    /// <summary>Студенты выбранных групп (null — все) с показателями за период и признаком зоны риска.</summary>
    public async Task<List<RiskStudentRow>> GetStudentRowsAsync(IReadOnlyCollection<int>? groupIds, DateOnly from, DateOnly to, bool usePeriod = true)
    {
        var settings = await _db.RiskSettings.AsNoTracking().FirstAsync();
        if (usePeriod) from = RiskFrom(settings, from, to);
        var idList = groupIds?.ToList();
        var allGroups = idList is null;
        var students = await _db.Students.AsNoTracking()
            .Where(s => allGroups || idList!.Contains(s.GroupId))
            .Select(s => new { s.Id, s.GroupId, GroupName = s.Group.Name, s.User.LastName, s.User.FirstName, s.User.MiddleName })
            .ToListAsync();
        var ids = students.Select(s => s.Id).ToHashSet();
        var stats = await LoadStatsAsync(from, to, ids);

        var rows = new List<RiskStudentRow>();
        foreach (var s in students.OrderBy(x => x.LastName).ThenBy(x => x.FirstName))
        {
            stats.TryGetValue(s.Id, out var st);
            st ??= new StudentStats();
            var absentPct = st.Total == 0 ? 0m : Math.Round(st.Absent * 100m / st.Total, 1);
            var avg = st.Avg;
            var unsat = st.Grades.Count(g => g == 2);
            var atRisk = IsAtRisk(st, settings);
            string reason = "";
            if (atRisk)
                reason = absentPct > settings.MaxAbsencePercent ? "Пропуски"
                    : avg.HasValue && avg.Value < settings.MinAverageGrade ? "Низкий балл" : "Неуд. оценки";
            var warning = !atRisk && (absentPct > settings.MaxAbsencePercent * 0.7m
                || (avg.HasValue && avg.Value < settings.MinAverageGrade + 0.3m));
            rows.Add(new RiskStudentRow(
                s.Id, $"{s.LastName} {s.FirstName}", ShortName(s.LastName, s.FirstName, s.MiddleName),
                s.GroupId, s.GroupName, avg, st.AttendancePercent, absentPct,
                st.Absent * 2, st.Excused * 2, unsat, atRisk, warning, reason));
        }
        return rows;
    }

    public Task<RiskSettings> GetSettingsAsync() => _db.RiskSettings.AsNoTracking().FirstAsync();

    public async Task<AdminDashboardViewModel> GetDashboardAsync(int? groupId, string? month)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearStart = AcademicYearStart(today);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);

        // Выбранный месяц (формат yyyy-MM), по умолчанию — текущий
        var monthStart = currentMonth;
        if (!string.IsNullOrEmpty(month) && DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var parsed)
            && parsed >= yearStart && parsed <= currentMonth)
            monthStart = parsed;
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var prevStart = monthStart.AddMonths(-1);

        var settings = await _db.RiskSettings.AsNoTracking().FirstAsync();

        var groups = await _db.Groups.AsNoTracking()
            .OrderBy(g => g.Name)
            .Select(g => new
            {
                g.Id, g.Name, g.Specialty,
                Curator = g.Curator == null ? null : new { g.Curator.User.LastName, g.Curator.User.FirstName, g.Curator.User.MiddleName }
            }).ToListAsync();

        var studentGroups = await _db.Students.AsNoTracking()
            .Select(s => new { s.Id, s.GroupId }).ToListAsync();

        var scope = groupId.HasValue
            ? studentGroups.Where(s => s.GroupId == groupId).Select(s => s.Id).ToHashSet()
            : studentGroups.Select(s => s.Id).ToHashSet();

        // Данные за выбранный и предыдущий месяц
        var att = await _db.Attendances.AsNoTracking()
            .Where(a => a.Lesson.Date >= prevStart && a.Lesson.Date <= monthEnd)
            .Select(a => new AttRow(a.StudentId, a.Lesson.Date, a.Status)).ToListAsync();
        var monthStats = await LoadStatsAsync(monthStart, monthEnd, null);

        decimal? Percent(IEnumerable<AttRow> rows)
        {
            var list = rows.ToList();
            return list.Count == 0 ? null : Math.Round(list.Count(r => IsPresent(r.Status)) * 100m / list.Count, 1);
        }

        var scopedAtt = att.Where(a => scope.Contains(a.StudentId)).ToList();
        var monthAtt = scopedAtt.Where(a => a.Date >= monthStart).ToList();
        var monthPercent = Percent(monthAtt);
        var prevPercent = Percent(scopedAtt.Where(a => a.Date < monthStart));

        var scopedStats = monthStats.Where(kv => scope.Contains(kv.Key)).Select(kv => kv.Value).ToList();
        var allGrades = scopedStats.SelectMany(s => s.Grades).ToList();
        var riskStats = settings.Period == RiskPeriod.Month
            ? monthStats
            : await LoadStatsAsync(RiskFrom(settings, monthStart, monthEnd), monthEnd, null);
        var atRiskIds = riskStats.Where(kv => scope.Contains(kv.Key) && IsAtRisk(kv.Value, settings)).Select(kv => kv.Key).ToHashSet();

        // Недели месяца: 1–7, 8–14, ...
        var weeks = new List<WeekPoint>();
        for (int i = 0; ; i++)
        {
            var from = monthStart.AddDays(i * 7);
            if (from > monthEnd || from > today) break;
            var to = from.AddDays(6) > monthEnd ? monthEnd : from.AddDays(6);
            weeks.Add(new WeekPoint($"{i + 1} неделя", Percent(monthAtt.Where(a => a.Date >= from && a.Date <= to))));
        }

        // По группам
        var rows = groups.Select(g =>
        {
            var ids = studentGroups.Where(s => s.GroupId == g.Id).Select(s => s.Id).ToHashSet();
            var st = monthStats.Where(kv => ids.Contains(kv.Key)).Select(kv => kv.Value).ToList();
            var gr = st.SelectMany(s => s.Grades).ToList();
            int total = st.Sum(s => s.Total), present = st.Sum(s => s.Present);
            return new GroupRow(
                g.Id, g.Name, g.Specialty,
                g.Curator == null ? "—" : ShortName(g.Curator.LastName, g.Curator.FirstName, g.Curator.MiddleName),
                ids.Count,
                gr.Count == 0 ? null : Math.Round((decimal)gr.Average(), 2),
                total == 0 ? null : Math.Round(present * 100m / total, 1),
                riskStats.Count(kv => ids.Contains(kv.Key) && IsAtRisk(kv.Value, settings)));
        }).ToList();

        var tableRows = groupId.HasValue ? rows.Where(r => r.Id == groupId).ToList() : rows;
        var riskByGroup = rows.Where(r => r.AtRisk > 0 && (!groupId.HasValue || r.Id == groupId))
            .OrderByDescending(r => r.AtRisk).ThenBy(r => r.Name)
            .Select(r => new GroupRisk(r.Id, r.Name, r.AtRisk)).ToList();

        var months = new List<MonthOption>();
        for (var m = yearStart; m <= currentMonth; m = m.AddMonths(1))
            months.Add(new MonthOption(m.ToString("yyyy-MM"), MonthNames[m.Month - 1]));

        return new AdminDashboardViewModel
        {
            GroupId = groupId,
            Month = monthStart.ToString("yyyy-MM"),
            MonthLabel = MonthNames[monthStart.Month - 1],
            Months = months,
            Groups = groups.Select(g => new GroupOption(g.Id, g.Name)).ToList(),
            TotalStudents = scope.Count,
            AverageGrade = allGrades.Count == 0 ? null : Math.Round((decimal)allGrades.Average(), 2),
            AttendancePercent = monthPercent,
            AttendanceDelta = monthPercent.HasValue && prevPercent.HasValue ? monthPercent - prevPercent : null,
            AtRiskCount = atRiskIds.Count,
            Weeks = weeks,
            RiskByGroup = riskByGroup,
            Rows = tableRows
        };
    }

    public static string ShortName(string last, string first, string? middle) =>
        $"{last} {first[0]}." + (string.IsNullOrEmpty(middle) ? "" : $"{middle[0]}.");
}
