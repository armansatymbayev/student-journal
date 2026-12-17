using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Недельная сетка расписания для любого набора занятий.</summary>
public class ScheduleService
{
    private readonly AppDbContext _db;
    public ScheduleService(AppDbContext db) => _db = db;

    private static readonly string[] DaysShort = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб" };
    private static readonly string[] DaysLong = { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота" };

    /// <param name="showGroup">true — в подписи занятия указывать группу (для преподавателя и администратора).</param>
    public async Task<StudentScheduleViewModel> BuildAsync(IQueryable<Lesson> source, int? week, bool showGroup)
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
                l.Date, l.PairNumber, l.Type,
                Subject = l.TeachingAssignment.Subject.Name,
                Group = l.TeachingAssignment.Group.Name,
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
                var type = StudentDashboardService.LessonTypeName(l.Type);
                var details = showGroup
                    ? $"{l.Group} · {type}"
                    : $"{AnalyticsService.ShortName(l.TLast, l.TFirst, l.TMiddle)} · {type}";
                list.Add(new ScheduleLesson(l.Subject, details));
            }
            model.Days.Add(day);
        }
        return model;
    }
}
