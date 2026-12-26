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

    /// <summary>Нагрузка для формы «Новое занятие».</summary>
    public async Task<List<ScheduleAssignment>> GetAsync()
    {
        var list = await _db.TeachingAssignments.AsNoTracking()
            .OrderBy(a => a.Subject.Name)
            .Select(a => new
            {
                a.Id, a.GroupId, Subject = a.Subject.Name,
                a.Teacher.User.LastName, a.Teacher.User.FirstName, a.Teacher.User.MiddleName
            }).ToListAsync();
        return list.Select(a => new ScheduleAssignment(a.Id, a.GroupId, a.Subject,
            AnalyticsService.ShortName(a.LastName, a.FirstName, a.MiddleName))).ToList();
    }

    public async Task<(string? Error, string Message)> CreateAsync(int assignmentId, DateOnly date, int pair, string? room)
    {
        if (date == default) return ("Укажите дату", "");
        if (date.DayOfWeek == DayOfWeek.Sunday) return ("Воскресенье — выходной", "");
        if (pair is < 1 or > 6) return ("Номер пары — от 1 до 6", "");
        room = string.IsNullOrWhiteSpace(room) ? null : room.Trim();
        if (room?.Length > 20) return ("Слишком длинный номер аудитории", "");

        var a = await _db.TeachingAssignments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == assignmentId);
        if (a is null) return ("Сначала назначьте нагрузку для этой группы", "");
        if (await BusyAsync(date, pair, a.GroupId, a.TeacherId)) return ("Группа или преподаватель уже заняты в это время", "");

        _db.Lessons.Add(new Lesson { TeachingAssignmentId = a.Id, Date = date, PairNumber = pair, Type = a.LoadType, Room = room });
        await _db.SaveChangesAsync();
        return (null, "Занятие добавлено");
    }

    /// <summary>Переносит занятия показанной недели на следующую; занятые пары пропускаются.</summary>
    public async Task<(string? Error, string Message)> CopyWeekAsync(int groupId, int week)
    {
        var monday = Monday(DateOnly.FromDateTime(DateTime.Today)).AddDays(week * 7);
        var saturday = monday.AddDays(5);
        var lessons = await _db.Lessons.AsNoTracking()
            .Where(l => l.TeachingAssignment.GroupId == groupId && l.Date >= monday && l.Date <= saturday)
            .Select(l => new { l.TeachingAssignmentId, l.TeachingAssignment.TeacherId, l.Date, l.PairNumber, l.Type, l.Room })
            .ToListAsync();
        if (lessons.Count == 0) return ("На этой неделе нет занятий", "");

        var added = 0;
        foreach (var l in lessons)
        {
            var date = l.Date.AddDays(7);
            if (await BusyAsync(date, l.PairNumber, groupId, l.TeacherId)) continue;
            _db.Lessons.Add(new Lesson
            {
                TeachingAssignmentId = l.TeachingAssignmentId, Date = date, PairNumber = l.PairNumber, Type = l.Type, Room = l.Room
            });
            added++;
        }
        if (added == 0) return ("На следующей неделе все эти пары уже заняты", "");
        await _db.SaveChangesAsync();
        return (null, $"Скопировано занятий: {added}");
    }

    // в одну пару группа и преподаватель могут быть только на одном занятии
    private Task<bool> BusyAsync(DateOnly date, int pair, int groupId, int teacherId) =>
        _db.Lessons.AnyAsync(l => l.Date == date && l.PairNumber == pair
            && (l.TeachingAssignment.GroupId == groupId || l.TeachingAssignment.TeacherId == teacherId));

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
