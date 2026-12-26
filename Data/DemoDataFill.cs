using Microsoft.EntityFrameworkCore;
using StudentJournal.Models;

namespace StudentJournal.Data;

/// <summary>
/// Заполняет пустые поля демонстрационных записей (аудитории, темы, шифры дисциплин и т. п.).
/// Каждый вид данных заполняется, только пока он пуст больше чем у половины записей.
/// Уже введённые значения не изменяются.
/// </summary>
public static class DemoDataFill
{
    private static readonly Dictionary<string, (string Code, string Department, string[] Topics)> Subjects = new()
    {
        ["Веб-программирование"] = ("СД-01", "Кафедра информационных технологий",
            new[] { "Структура HTML-документа", "Стили и вёрстка CSS", "Основы JavaScript", "Формы и проверка данных", "Архитектура MVC", "Работа с базой данных" }),
        ["Базы данных"] = ("СД-02", "Кафедра информационных технологий",
            new[] { "Реляционная модель", "Нормализация", "Запросы SELECT", "Соединение таблиц", "Индексы", "Транзакции" }),
        ["Математика"] = ("ОД-01", "Кафедра общеобразовательных дисциплин",
            new[] { "Матрицы и определители", "Системы уравнений", "Производная", "Интеграл", "Теория вероятностей", "Элементы статистики" }),
        ["Английский язык"] = ("ОД-02", "Кафедра общеобразовательных дисциплин",
            new[] { "Профессиональная лексика", "Чтение технической документации", "Деловая переписка", "Времена глагола", "Диалог на рабочем месте", "Презентация проекта" }),
        ["Электротехника"] = ("СД-03", "Кафедра электротехники",
            new[] { "Закон Ома", "Законы Кирхгофа", "Цепи постоянного тока", "Цепи переменного тока", "Трансформаторы", "Измерительные приборы" }),
        ["Основы экономики"] = ("ОД-03", "Кафедра экономики",
            new[] { "Спрос и предложение", "Издержки производства", "Прибыль и рентабельность", "Налоги", "Рынок труда", "Бизнес-план" }),
    };

    private static readonly string[] Rooms = { "101", "204", "207", "305", "312", "118" };

    private static bool MostlyEmpty<T>(IReadOnlyCollection<T> list, Func<T, bool> empty) =>
        list.Count > 0 && list.Count(empty) * 2 > list.Count;

    public static async Task FillAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var groups = await db.Groups.ToListAsync();
        var subjects = await db.Subjects.ToListAsync();
        var teachers = await db.Teachers.ToListAsync();
        var students = await db.Students.ToListAsync();
        var load = await db.TeachingAssignments.ToListAsync();
        var lessons = await db.Lessons.OrderBy(l => l.Date).ThenBy(l => l.PairNumber).ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var year = today.Month >= 9 ? today.Year : today.Year - 1;

        if (MostlyEmpty(groups, g => g.EnrollmentYear is null))
            foreach (var g in groups) g.EnrollmentYear ??= year - g.Course + 1;
        if (MostlyEmpty(groups, g => g.Capacity is null))
            foreach (var g in groups) g.Capacity ??= 30;

        if (MostlyEmpty(students, s => s.EnrolledAt is null))
        {
            var courses = groups.ToDictionary(g => g.Id, g => g.Course);
            foreach (var s in students)
                s.EnrolledAt ??= new DateOnly(year - courses[s.GroupId] + 1, 9, 1);
        }

        if (MostlyEmpty(subjects, s => string.IsNullOrEmpty(s.Code)))
            foreach (var s in subjects)
                if (string.IsNullOrEmpty(s.Code) && Subjects.TryGetValue(s.Name, out var info)) s.Code = info.Code;

        if (MostlyEmpty(subjects, s => string.IsNullOrEmpty(s.Specialty)))
            foreach (var s in subjects.Where(s => string.IsNullOrEmpty(s.Specialty)))
            {
                var groupIds = load.Where(a => a.SubjectId == s.Id).Select(a => a.GroupId).ToHashSet();
                s.Specialty = groups.FirstOrDefault(g => groupIds.Contains(g.Id))?.Specialty;
            }

        if (MostlyEmpty(teachers, t => string.IsNullOrEmpty(t.Department)))
            foreach (var t in teachers.Where(t => string.IsNullOrEmpty(t.Department)))
            {
                var subjectId = load.FirstOrDefault(a => a.TeacherId == t.Id)?.SubjectId;
                var name = subjects.FirstOrDefault(s => s.Id == subjectId)?.Name;
                if (name is not null && Subjects.TryGetValue(name, out var info)) t.Department = info.Department;
            }

        if (MostlyEmpty(load, a => a.Hours is null))
            foreach (var a in load) a.Hours ??= 72;

        if (MostlyEmpty(lessons, l => string.IsNullOrEmpty(l.Room)))
            foreach (var l in lessons.Where(l => string.IsNullOrEmpty(l.Room)))
                l.Room = Rooms[l.TeachingAssignmentId % Rooms.Length];

        if (MostlyEmpty(lessons, l => string.IsNullOrEmpty(l.Topic)))
        {
            var subjectNames = subjects.ToDictionary(s => s.Id, s => s.Name);
            foreach (var group in lessons.GroupBy(l => l.TeachingAssignmentId))
            {
                var assignment = load.First(a => a.Id == group.Key);
                if (!Subjects.TryGetValue(subjectNames[assignment.SubjectId], out var info)) continue;
                var i = 0;
                foreach (var l in group)
                {
                    // одна тема идёт два занятия подряд
                    if (string.IsNullOrEmpty(l.Topic)) l.Topic = info.Topics[i / 2 % info.Topics.Length];
                    i++;
                }
            }
        }

        await db.SaveChangesAsync();
    }
}
