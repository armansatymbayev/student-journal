namespace StudentJournal.ViewModels;

public record MonthOption(string Value, string Label);
public record GroupOption(int Id, string Name);
public record WeekPoint(string Label, decimal? Percent);
public record GroupRisk(int GroupId, string Name, int Count);
public record GroupRow(int Id, string Name, string Specialty, string Curator, int Students,
    decimal? AverageGrade, decimal? AttendancePercent, int AtRisk);

public class AdminDashboardViewModel
{
    public int? GroupId { get; set; }
    public string Month { get; set; } = string.Empty;
    public string MonthLabel { get; set; } = string.Empty;
    public List<MonthOption> Months { get; set; } = new();
    public List<GroupOption> Groups { get; set; } = new();

    public int TotalStudents { get; set; }
    public decimal? AverageGrade { get; set; }
    public decimal? AttendancePercent { get; set; }
    /// <summary>Изменение посещаемости к прошлому месяцу, в процентных пунктах.</summary>
    public decimal? AttendanceDelta { get; set; }
    public int AtRiskCount { get; set; }

    public List<WeekPoint> Weeks { get; set; } = new();
    public List<GroupRisk> RiskByGroup { get; set; } = new();
    public List<GroupRow> Rows { get; set; } = new();
}
