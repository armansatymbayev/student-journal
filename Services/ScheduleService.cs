using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Подпись под названием дисциплины в сетке расписания.</summary>
public enum ScheduleDetails { Teacher, Group }

/// <summary>Недельное расписание (Пн–Сб) для любого набора занятий.</summary>
public class ScheduleService
{
    private readonly AppDbContext _db;
    public ScheduleService(AppDbContext db) => _db = db;

    private static readonly string[] DaysShort = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб" };
    private static readonly string[] DaysLong = { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота" };

    public async Task<StudentScheduleViewModel> BuildAsync(IQueryable<Lesson> source, int? week, ScheduleDetails kind)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var offset = Math.Clamp(week ?? 0, -20, 20);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)).AddDays(offset * 7);
        var saturday = monday.AddDays(5);

        var lessons = await source.AsNoTracking()
            .Where(l => l.Date >= monday && l.Date <= saturday)
            .OrderBy(l => l.Date).ThenBy(l => l.PairNumber)
            .Select(l => new
            {
                l.Id, l.Date, l.PairNumber, l.Room,
                Marked = l.Grades.Any() || l.Attendances.Any(),
                Subject = l.TeachingAssignment.Subject.Name,
                Group = l.TeachingAssignment.Group.Name,
                TLast = l.TeachingAssignment.Teacher.User.LastName,
                TFirst = l.TeachingAssignment.Teacher.User.FirstName,
                TMiddle = l.TeachingAssignment.Teacher.User.MiddleName
            }).ToListAsync();

        // пять пар, как на макете; шестая появляется, только если она занята
        var pairs = lessons.Any(l => l.PairNumber > 5) ? 6 : 5;

        var model = new StudentScheduleViewModel
        {
            Week = offset,
            WeekLabel = monday.Month == saturday.Month
                ? $"{monday.Day}–{saturday:d MMMM yyyy}"
                : $"{monday:d MMMM} – {saturday:d MMMM yyyy}",
            Pairs = Enumerable.Range(1, pairs).ToList(),
            PairTimes = StudentDashboardService.Bells.ToDictionary(
                b => b.Key, b => $"{b.Value.Start:HH\\:mm}–{b.Value.End:HH\\:mm}")
        };

        for (var i = 0; i < 6; i++)
        {
            var date = monday.AddDays(i);
            var day = new ScheduleDay
            {
                Short = $"{DaysShort[i]} {date.Day}",
                Long = $"{DaysLong[i]}, {date:d MMMM}",
                IsToday = date == today
            };
            foreach (var l in lessons.Where(x => x.Date == date))
            {
                if (!day.ByPair.TryGetValue(l.PairNumber, out var list))
                    day.ByPair[l.PairNumber] = list = new List<ScheduleLesson>();
                var who = kind == ScheduleDetails.Group ? l.Group : AnalyticsService.ShortName(l.TLast, l.TFirst, l.TMiddle);
                var details = string.IsNullOrEmpty(l.Room) ? who : $"{who} · ауд. {l.Room}";
                list.Add(new ScheduleLesson(l.Subject, details, l.Id, !l.Marked));
            }
            model.Days.Add(day);
        }
        return model;
    }
}
