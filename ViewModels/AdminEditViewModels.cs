namespace StudentJournal.ViewModels;

/// <summary>Данные формы создания и изменения пользователя.</summary>
public class UserInput
{
    public string? Id { get; set; }
    public string Role { get; set; } = "Student";
    public string? LastName { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string? Email { get; set; }
    public int? GroupId { get; set; }
    public string? RecordBookNumber { get; set; }
    public string? Position { get; set; }
    public string? Phone { get; set; }
    public DateOnly? EnrolledAt { get; set; }
    public string? Department { get; set; }
    public bool Invite { get; set; }
    public bool OnLeave { get; set; }
    public bool Active { get; set; } = true;
}

public record ScheduleAssignment(int Id, int GroupId, string Subject, string Teacher);

/// <summary>Отчёт в виде таблицы: для файла CSV и для печатной версии (PDF).</summary>
public record ReportTable(string Title, string Subtitle, string FileName, string[] Headers, List<string[]> Rows)
{
    public byte[] ToCsv()
    {
        static string Esc(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var sb = new System.Text.StringBuilder();
        foreach (var row in Rows.Prepend(Headers))
            sb.AppendLine(string.Join(';', row.Select(Esc)));
        var utf8 = System.Text.Encoding.UTF8;
        return utf8.GetPreamble().Concat(utf8.GetBytes(sb.ToString())).ToArray();
    }
}

public record ReportType(string Key, string Title, string Description);

public class ReportQuery
{
    public string? Type { get; set; }
    public int? GroupId { get; set; }
    public int? SubjectId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Format { get; set; }
}

public class ReportPage
{
    public List<ReportType> Types { get; set; } = new();
    public string Type { get; set; } = "";
    public List<SelectOption> Groups { get; set; } = new();
    public List<SelectOption> Subjects { get; set; } = new();
    public int GroupId { get; set; }
    public int? SubjectId { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public ReportTable Table { get; set; } = null!;
}
