namespace StudentJournal.ViewModels;

public record RiskStudentRow(int Id, string FullName, string ShortName, int GroupId, string Group,
    decimal? Average, decimal? AttendancePercent, decimal AbsencePercent,
    int AbsentHours, int ExcusedHours, int Unsatisfactory, bool AtRisk, bool Warning, string Reason)
{
    public string LevelName => AtRisk ? "Высокий" : Warning ? "Средний" : "Низкий";
    public string LevelTone => AtRisk ? "danger" : Warning ? "warning" : "success";
}

// ---------- Преподаватель: главная ----------
public record TeacherLessonRow(int LessonId, string Pair, string Time, string Subject, string Group, bool Filled);
public record TeacherGroupRow(int GroupId, string Name, int Students, decimal? Attendance, decimal? Average);

public class TeacherHomeViewModel
{
    public string Greeting { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public int Groups { get; set; }
    public int Students { get; set; }
    public int PairsToday { get; set; }
    public int Unfilled { get; set; }
    public List<TeacherLessonRow> Today { get; set; } = new();
    public List<TeacherGroupRow> MyGroups { get; set; } = new();
}

// ---------- Журнал ----------
public class JournalRow
{
    public int StudentId { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Present";
    public int? Grade { get; set; }
    public string? Comment { get; set; }
}

public class JournalViewModel
{
    public int LessonId { get; set; }
    public string Subtitle { get; set; } = "";
    public List<SelectOption> Lessons { get; set; } = new();
    public List<JournalRow> Rows { get; set; } = new();
    public string? Saved { get; set; }
}

public class JournalSaveInput
{
    public int LessonId { get; set; }
    public List<JournalRow> Rows { get; set; } = new();
}

// ---------- Ведомость ----------
public record StatementRow(string Name, List<int> Grades, decimal? Average, int Absences, string Result, string Tone);

public class StatementViewModel
{
    public int AssignmentId { get; set; }
    public string Subtitle { get; set; } = "";
    public decimal? GroupAverage { get; set; }
    public decimal? GroupAttendance { get; set; }
    public int Unsatisfactory { get; set; }
    public List<SelectOption> Assignments { get; set; } = new();
    public List<StatementRow> Rows { get; set; } = new();
}

// ---------- Отчёты ----------
public class ReportsViewModel
{
    public string Type { get; set; } = "grades";
    public int AssignmentId { get; set; }
    public List<SelectOption> Types { get; set; } = new();
    public List<SelectOption> Assignments { get; set; } = new();
}

// ---------- Куратор ----------
public class CuratorGroupViewModel
{
    public string GroupName { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public decimal? Average { get; set; }
    public decimal? Attendance { get; set; }
    public int AtRisk { get; set; }
    public int Students { get; set; }
    public string Month { get; set; } = "";
    public string Level { get; set; } = "";
    public List<RiskStudentRow> Rows { get; set; } = new();
}

public record StudentSubjectRow(string Subject, string Teacher, List<int> Grades, decimal? Average, int AbsentHours, string Control);

public class CuratorStudentViewModel
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public RiskStudentRow Row { get; set; } = null!;
    public string ReasonText { get; set; } = "";
    public List<StudentSubjectRow> Subjects { get; set; } = new();
}

// ---------- Администратор ----------
public record AdminGroupRow(int Id, string Name, string Specialty, int Course, string Curator, int Students);
public record AdminTeacherRow(int Id, string FullName, string Position, string Email, int Groups, int Hours);
public record AdminSubjectRow(int Id, string Name, int? TotalHours, int Teachers);
public record AdminLoadRow(int Id, string Teacher, string Subject, string Group, string Period);
public record AdminUserRow(string Id, string FullName, string Email, string Roles, bool Active);

public class AdminGroupsViewModel
{
    public string Query { get; set; } = "";
    public List<AdminGroupRow> Rows { get; set; } = new();
    public List<SelectOption> Curators { get; set; } = new();
}

public class AdminGroupViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public decimal? Average { get; set; }
    public decimal? Attendance { get; set; }
    public int AtRisk { get; set; }
    public List<RiskStudentRow> Rows { get; set; } = new();
}

public class AdminLoadViewModel
{
    public List<AdminLoadRow> Rows { get; set; } = new();
    public List<SelectOption> Teachers { get; set; } = new();
    public List<SelectOption> Subjects { get; set; } = new();
    public List<SelectOption> Groups { get; set; } = new();
}

public class AdminRiskViewModel
{
    public string Month { get; set; } = "";
    public int? GroupId { get; set; }
    public List<SelectOption> Groups { get; set; } = new();
    public List<RiskStudentRow> Rows { get; set; } = new();
}

public class ThresholdsInput
{
    [System.ComponentModel.DataAnnotations.Range(1, 100, ErrorMessage = "Укажите число от 1 до 100")]
    public decimal MaxAbsencePercent { get; set; }

    [System.ComponentModel.DataAnnotations.Range(2, 5, ErrorMessage = "Укажите число от 2 до 5")]
    public decimal MinAverageGrade { get; set; }

    [System.ComponentModel.DataAnnotations.Range(0, 50, ErrorMessage = "Укажите число от 0 до 50")]
    public int MaxUnsatisfactoryGrades { get; set; }
}
