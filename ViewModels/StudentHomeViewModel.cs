namespace StudentJournal.ViewModels;

public record TodayLesson(string Pair, string Time, string Subject, string Meta, string Status, string Tone);
public record RecentGrade(int Value, string Subject, string Meta, string Date);
public record ChartPoint(string Label, decimal? Mine, decimal? Group);

public class StudentHomeViewModel
{
    public int StudentId { get; set; }
    public string Greeting { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string MonthLower { get; set; } = "";

    public decimal? AverageGrade { get; set; }
    public decimal? AverageDelta { get; set; }
    public string PrevMonthDative { get; set; } = "";
    public decimal? AttendancePercent { get; set; }
    public int Absences { get; set; }
    public int ExcusedAbsences { get; set; }

    public List<TodayLesson> TodayLessons { get; set; } = new();
    public List<RecentGrade> RecentGrades { get; set; } = new();

    public string Period { get; set; } = "weeks";
    public List<ChartPoint> Points { get; set; } = new();
    public decimal Threshold { get; set; }
}
