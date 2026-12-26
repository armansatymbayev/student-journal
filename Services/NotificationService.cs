using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;

namespace StudentJournal.Services;

/// <summary>Что изменилось у студента на занятии и о чём ему стоит написать.</summary>
public record JournalChange(int StudentId, int? NewGrade, bool NewAbsence);

/// <summary>
/// Письма студентам о новых оценках и пропусках. Отправляются после сохранения журнала в фоне,
/// чтобы преподаватель не ждал почтовый сервис.
/// </summary>
public class NotificationService
{
    // Учётные записи демо-данных: почты не существует, письма на неё только портят репутацию отправителя
    private static readonly Regex DemoEmail = new(@"^(student|teacher)\d+@kvptk\.kz$", RegexOptions.IgnoreCase);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(IServiceScopeFactory scopes, ILogger<NotificationService> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    private static DateOnly? _remindedOn;
    private static readonly SemaphoreSlim RemindLock = new(1, 1);

    /// <summary>Письма с парами на сегодня. Второй запуск в тот же день ничего не отправляет.</summary>
    public async Task<int> SendLessonRemindersAsync(DateOnly today)
    {
        await RemindLock.WaitAsync();
        try
        {
            if (_remindedOn == today) return 0;

            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();

            var lessons = await db.Lessons.AsNoTracking().Where(l => l.Date == today)
                .Select(l => new
                {
                    l.PairNumber, l.Room, l.TeachingAssignment.GroupId,
                    Subject = l.TeachingAssignment.Subject.Name
                }).ToListAsync();
            var groupIds = lessons.Select(l => l.GroupId).Distinct().ToList();
            var students = await db.Students.AsNoTracking()
                .Where(s => groupIds.Contains(s.GroupId) && s.User.NotifyLessons && s.User.IsActive)
                .Select(s => new { s.GroupId, s.User.Email, s.User.FirstName }).ToListAsync();

            var sent = 0;
            foreach (var s in students)
            {
                if (s.Email is null || DemoEmail.IsMatch(s.Email)) continue;

                var pairs = lessons.Where(l => l.GroupId == s.GroupId).OrderBy(l => l.PairNumber)
                    .Select(l => $"{l.PairNumber} пара{Time(l.PairNumber)}: {l.Subject}" + (string.IsNullOrEmpty(l.Room) ? "" : $", ауд. {l.Room}"));
                try
                {
                    await email.SendAsync(s.Email, "Пары на сегодня",
                        EmailTemplates.Notice("Пары на сегодня", s.FirstName,
                            $"Расписание на {today:dd.MM.yyyy}. {string.Join("; ", pairs)}."));
                    sent++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Не удалось отправить напоминание о парах");
                }
            }

            _remindedOn = today;
            return sent;
        }
        finally
        {
            RemindLock.Release();
        }
    }

    private static string Time(int pair) =>
        StudentDashboardService.Bells.TryGetValue(pair, out var b) ? $" ({b.Start:HH\\:mm})" : "";

    public void JournalSaved(int lessonId, IReadOnlyCollection<JournalChange> changes)
    {
        if (changes.Count > 0) _ = Task.Run(() => SendAsync(lessonId, changes));
    }

    private async Task SendAsync(int lessonId, IReadOnlyCollection<JournalChange> changes)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();

            var lesson = await db.Lessons.AsNoTracking().Where(l => l.Id == lessonId)
                .Select(l => new { l.Date, Subject = l.TeachingAssignment.Subject.Name }).FirstOrDefaultAsync();
            if (lesson is null) return;

            var ids = changes.Select(c => c.StudentId).ToList();
            var students = await db.Students.AsNoTracking().Where(s => ids.Contains(s.Id))
                .Select(s => new { s.Id, s.User.Email, s.User.FirstName, s.User.NotifyGrades, s.User.NotifyAbsences })
                .ToListAsync();

            var when = $"{lesson.Subject}, {lesson.Date:dd.MM.yyyy}";
            foreach (var change in changes)
            {
                var s = students.FirstOrDefault(x => x.Id == change.StudentId);
                if (s?.Email is null || DemoEmail.IsMatch(s.Email)) continue;

                if (change.NewGrade is int grade && s.NotifyGrades)
                    await email.SendAsync(s.Email, "Новая оценка",
                        EmailTemplates.Notice("Новая оценка", s.FirstName, $"Вам поставили оценку {grade}. {when}."));
                if (change.NewAbsence && s.NotifyAbsences)
                    await email.SendAsync(s.Email, "Отмечен пропуск",
                        EmailTemplates.Notice("Отмечен пропуск", s.FirstName,
                            $"У вас отмечен пропуск занятия. {when}. Если причина уважительная, передайте документ куратору."));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось отправить уведомления по занятию {LessonId}", lessonId);
        }
    }
}
