using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Редактирование расписания: добавление и удаление занятий.</summary>
public class ScheduleEditService
{
    private readonly AppDbContext _db;
    public ScheduleEditService(AppDbContext db) => _db = db;

    private static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>Смещение недели относительно текущей — чтобы вернуться к изменённой дате.</summary>
    public static int WeekOf(DateOnly date) =>
        (Monday(date).DayNumber - Monday(DateOnly.FromDateTime(DateTime.Today)).DayNumber) / 7;

    public async Task<ScheduleEditViewModel> GetAsync(int? groupId, int week)
    {
        var monday = Monday(DateOnly.FromDateTime(DateTime.Today)).AddDays(week * 7);
        var sunday = monday.AddDays(6);

        var assignments = await _db.TeachingAssignments.AsNoTracking()
            .Where(a => a.GroupId == groupId)
            .OrderBy(a => a.Subject.Name)
            .Select(a => new
            {
                a.Id, a.Semester, Subject = a.Subject.Name,
                a.Teacher.User.LastName, a.Teacher.User.FirstName, a.Teacher.User.MiddleName
            }).ToListAsync();

        var lessons = await _db.Lessons.AsNoTracking()
            .Where(l => l.TeachingAssignment.GroupId == groupId && l.Date >= monday && l.Date <= sunday)
            .OrderBy(l => l.Date).ThenBy(l => l.PairNumber)
            .Select(l => new
            {
                l.Id, l.Date, l.PairNumber, l.Type,
                Subject = l.TeachingAssignment.Subject.Name,
                l.TeachingAssignment.Teacher.User.LastName,
                l.TeachingAssignment.Teacher.User.FirstName,
                l.TeachingAssignment.Teacher.User.MiddleName,
                Marked = l.Grades.Any() || l.Attendances.Any()
            }).ToListAsync();

        return new ScheduleEditViewModel
        {
            GroupId = groupId,
            Week = week,
            DefaultDate = monday.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            Assignments = assignments.Select(a => new SelectOption(a.Id.ToString(),
                $"{a.Subject} — {AnalyticsService.ShortName(a.LastName, a.FirstName, a.MiddleName)} ({a.Semester} сем.)")).ToList(),
            Rows = lessons.Select(l => new ScheduleEditRow(l.Id, l.Date.ToString("ddd, d MMMM"), l.PairNumber, l.Subject,
                AnalyticsService.ShortName(l.LastName, l.FirstName, l.MiddleName),
                StudentDashboardService.LessonTypeName(l.Type), !l.Marked)).ToList()
        };
    }

    /// <summary>Добавляет занятие на выбранную дату и, при необходимости, на следующие недели.</summary>
    public async Task<(string? Error, string Message)> CreateAsync(int assignmentId, DateOnly date, int pair,
        LessonType type, string? topic, int weeks)
    {
        if (date == default) return ("Укажите дату", "");
        if (date.DayOfWeek == DayOfWeek.Sunday) return ("Воскресенье — выходной", "");
        if (pair is < 1 or > 6) return ("Номер пары — от 1 до 6", "");
        if (!Enum.IsDefined(type)) return ("Выберите тип занятия", "");
        weeks = Math.Clamp(weeks, 1, 18);

        var a = await _db.TeachingAssignments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == assignmentId);
        if (a is null) return ("Сначала назначьте нагрузку для этой группы", "");

        var added = 0;
        var busy = 0;
        for (var i = 0; i < weeks; i++)
        {
            var day = date.AddDays(i * 7);
            // в одну пару группа и преподаватель могут быть только на одном занятии
            var taken = await _db.Lessons.AnyAsync(l => l.Date == day && l.PairNumber == pair
                && (l.TeachingAssignment.GroupId == a.GroupId || l.TeachingAssignment.TeacherId == a.TeacherId));
            if (taken) { busy++; continue; }
            _db.Lessons.Add(new Lesson
            {
                TeachingAssignmentId = a.Id, Date = day, PairNumber = pair, Type = type,
                Topic = string.IsNullOrWhiteSpace(topic) ? null : topic.Trim()
            });
            added++;
        }
        if (added == 0) return ("Группа или преподаватель уже заняты в это время", "");
        await _db.SaveChangesAsync();
        return (null, busy == 0 ? $"Добавлено занятий: {added}" : $"Добавлено занятий: {added}, пропущено из-за пересечений: {busy}");
    }

    public async Task<string?> DeleteAsync(int id)
    {
        var lesson = await _db.Lessons.FirstOrDefaultAsync(l => l.Id == id);
        if (lesson is null) return "Занятие не найдено";
        if (await _db.Grades.AnyAsync(g => g.LessonId == id) || await _db.Attendances.AnyAsync(x => x.LessonId == id))
            return "По занятию уже есть отметки — удалить его нельзя";
        _db.Lessons.Remove(lesson);
        await _db.SaveChangesAsync();
        return null;
    }
}
