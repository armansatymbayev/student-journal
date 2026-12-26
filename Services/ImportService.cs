using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

public record ImportResult(int Added, List<string> Errors, List<string> Passwords);

/// <summary>Загрузка списков из Excel по шаблону.</summary>
public class ImportService
{
    public static readonly Dictionary<string, string[]> Templates = new()
    {
        ["students"] = new[] { "Фамилия", "Имя", "Отчество", "E-mail", "Группа" },
        ["teachers"] = new[] { "Фамилия", "Имя", "Отчество", "E-mail", "Кафедра" },
        ["subjects"] = new[] { "Название", "Код", "Специальность", "Контроль", "Часы" },
        ["load"] = new[] { "E-mail преподавателя", "Дисциплина", "Группа", "Вид занятий", "Часы" }
    };

    private readonly AppDbContext _db;
    private readonly UserAdminService _users;

    public ImportService(AppDbContext db, UserAdminService users)
    {
        _db = db;
        _users = users;
    }

    public async Task<ImportResult> ImportAsync(string kind, Stream file, bool skipErrors)
    {
        var result = new ImportResult(0, new List<string>(), new List<string>());
        List<string[]> rows;
        try { rows = Xlsx.Read(file); }
        catch (Exception e) when (e is InvalidDataException or System.Xml.XmlException)
        {
            result.Errors.Add("Не удалось прочитать файл. Нужен .xlsx по шаблону.");
            return result;
        }
        if (rows.Count < 2) { result.Errors.Add("В файле нет строк с данными"); return result; }
        if (rows.Count > 501) { result.Errors.Add("Не больше 500 строк за один раз"); return result; }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var added = 0;
        for (var i = 1; i < rows.Count; i++)
        {
            string Cell(int n) => n < rows[i].Length ? rows[i][n] : "";
            var (error, password) = kind switch
            {
                "students" => await StudentAsync(Cell),
                "teachers" => await _users.CreateAsync(new UserInput
                {
                    Role = Roles.Teacher, LastName = Cell(0), FirstName = Cell(1), MiddleName = Cell(2),
                    Email = Cell(3), Department = Cell(4)
                }),
                "subjects" => (await SubjectAsync(Cell), null),
                "load" => (await LoadAsync(Cell), null),
                _ => ("Неизвестный вид импорта", null)
            };
            if (error is not null) { result.Errors.Add($"Строка {i + 1}: {error}"); continue; }
            added++;
            if (password is not null) result.Passwords.Add($"{Cell(3)} — {password}");
        }

        // без пропуска ошибок загружается только полностью верный файл
        if (result.Errors.Count > 0 && !skipErrors) return new ImportResult(0, result.Errors, new List<string>());
        await transaction.CommitAsync();
        return result with { Added = added };
    }

    private async Task<(string?, string?)> StudentAsync(Func<int, string> cell)
    {
        var group = cell(4);
        var id = await _db.Groups.Where(g => g.Name == group).Select(g => (int?)g.Id).FirstOrDefaultAsync();
        if (id is null) return ($"нет группы «{group}»", null);
        return await _users.CreateAsync(new UserInput
        {
            Role = Roles.Student, LastName = cell(0), FirstName = cell(1), MiddleName = cell(2),
            Email = cell(3), GroupId = id
        });
    }

    private async Task<string?> SubjectAsync(Func<int, string> cell)
    {
        var name = cell(0);
        if (name.Length is 0 or > 200) return "укажите название";
        if (await _db.Subjects.AnyAsync(s => s.Name == name)) return $"дисциплина «{name}» уже есть";
        var control = cell(3).ToLower();
        _db.Subjects.Add(new Subject
        {
            Name = name,
            Code = cell(1).Length is > 0 and <= 20 ? cell(1) : null,
            Specialty = cell(2).Length is > 0 and <= 200 ? cell(2) : null,
            ControlType = control.StartsWith("диф") ? ControlType.DiffCredit : control.StartsWith("зач") ? ControlType.Credit : ControlType.Exam,
            TotalHours = int.TryParse(cell(4), out var h) && h > 0 ? h : null
        });
        await _db.SaveChangesAsync();
        return null;
    }

    private async Task<string?> LoadAsync(Func<int, string> cell)
    {
        var (email, subject, group) = (cell(0).ToUpper(), cell(1), cell(2));
        var teacher = await _db.Teachers.Where(t => t.User.NormalizedEmail == email).Select(t => (int?)t.Id).FirstOrDefaultAsync();
        var subjectId = await _db.Subjects.Where(s => s.Name == subject).Select(s => (int?)s.Id).FirstOrDefaultAsync();
        var groupId = await _db.Groups.Where(g => g.Name == group).Select(g => (int?)g.Id).FirstOrDefaultAsync();
        if (teacher is null) return "преподаватель не найден";
        if (subjectId is null) return $"нет дисциплины «{subject}»";
        if (groupId is null) return $"нет группы «{group}»";

        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = AnalyticsService.AcademicYearStart(today);
        var year = $"{start.Year}-{start.Year + 1}";
        var semester = today.Month >= 9 ? 1 : 2;
        if (await _db.TeachingAssignments.AnyAsync(a => a.TeacherId == teacher && a.SubjectId == subjectId
                && a.GroupId == groupId && a.AcademicYear == year && a.Semester == semester))
            return "такая нагрузка уже назначена";

        _db.TeachingAssignments.Add(new TeachingAssignment
        {
            TeacherId = teacher.Value, SubjectId = subjectId.Value, GroupId = groupId.Value,
            AcademicYear = year, Semester = semester,
            LoadType = cell(3).ToLower().StartsWith("пр") ? LessonType.Practice : LessonType.Lecture,
            Hours = int.TryParse(cell(4), out var h) && h > 0 ? h : null
        });
        await _db.SaveChangesAsync();
        return null;
    }
}
