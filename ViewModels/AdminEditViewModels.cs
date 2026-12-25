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
}

public record ScheduleEditRow(int Id, string Date, int Pair, string Subject, string Teacher, string Type, bool CanDelete);

public class ScheduleEditViewModel
{
    public int? GroupId { get; set; }
    public int Week { get; set; }
    public string DefaultDate { get; set; } = string.Empty;
    public List<SelectOption> Assignments { get; set; } = new();
    public List<ScheduleEditRow> Rows { get; set; } = new();
}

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
