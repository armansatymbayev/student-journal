using StudentJournal.Models;
namespace StudentJournal.ViewModels;

public record RiskStudentRow(int Id, string FullName, string ShortName, int GroupId, string Group,
    decimal? Average, decimal? AttendancePercent, decimal AbsencePercent,
    int AbsentHours, int ExcusedHours, int Unsatisfactory, bool AtRisk, bool Warning, string Reason)
{
    public string LevelName => AtRisk ? "Высокий" : Warning ? "Средний" : "Низкий";
    public string LevelTone => AtRisk ? "danger" : Warning ? "warning" : "success";
}

// ---------- Преподаватель: главная ----------
public record TeacherLessonRow(int LessonId, string Pair, string Time, string Subject, string Group, bool Filled, string? Room = null);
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
    public List<JournalLesson> Options { get; set; } = new();
    public string LessonTypeName { get; set; } = "";
    public string? Saved { get; set; }
}

public class JournalSaveInput
{
    public int LessonId { get; set; }
    public List<JournalRow> Rows { get; set; } = new();
}

// ---------- Ведомость ----------
public record StatementRow(string Name, List<int> Grades, decimal? Average, int Absences, int Excused, string Result, string Tone);
public record JournalLesson(int Id, string Group, string Subject, DateOnly Date, int Pair);

public class StatementViewModel
{
    public int AssignmentId { get; set; }
    public int GroupId { get; set; }
    public int SubjectId { get; set; }
    public List<(int Id, string Group, string Subject)> Choices { get; set; } = new();
    public string Subtitle { get; set; } = "";
    public decimal? GroupAverage { get; set; }
    public decimal? GroupAttendance { get; set; }
    public int Unsatisfactory { get; set; }
    public List<SelectOption> Assignments { get; set; } = new();
    public List<StatementRow> Rows { get; set; } = new();
}

// ---------- Отчёты ----------

// ---------- Куратор ----------
public class CuratorGroupViewModel
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public decimal? Average { get; set; }
    public decimal? Attendance { get; set; }
    public int AtRisk { get; set; }
    public int Students { get; set; }
    public string Month { get; set; } = "";
    public List<RiskStudentRow> Rows { get; set; } = new();
    public List<string> Emails { get; set; } = new();
    public List<CuratorSubjectRow> Subjects { get; set; } = new();
    public StudentScheduleViewModel Schedule { get; set; } = new();
}

public record CuratorSubjectRow(string Subject, string Teacher, Models.ControlType Control);
public record CuratorAbsenceRow(int Id, int StudentId, string Name, DateOnly Date, string Subject, bool Excused, string? Document);

public class CuratorAbsencesViewModel
{
    public string GroupName { get; set; } = "";
    public string Month { get; set; } = "";
    public string MonthTitle { get; set; } = "";
    public List<CuratorAbsenceRow> Rows { get; set; } = new();
}

// ---------- Администратор ----------
public record AdminGroupRow(int Id, string Name, string Specialty, int Course, string Curator, int Students,
    decimal? Average, decimal? Attendance, int AtRisk);
public record AdminGroupLoad(string Subject, string Teacher, Models.LessonType Type, int? Hours);
public record AdminTeacherRow(int Id, string UserId, string FullName, string Department, List<string> Subjects, int Hours, string Curates, bool OnLeave);
public record AdminSubjectRow(int Id, string Name, string? Code, string? Specialty, Models.ControlType Control, int? TotalHours,
    int? TeacherId, string Teacher, bool Archived);
public record AdminLoadRow(int Id, string Teacher, string Subject, string Group, Models.LessonType Type, int? Hours);
public record AdminUserRow(string Id, string FullName, string Email, string Roles, bool Active, DateTime? LastLogin);

public class AdminGroupsViewModel
{
    public string Query { get; set; } = "";
    public List<AdminGroupRow> Rows { get; set; } = new();
    public List<SelectOption> Curators { get; set; } = new();
    public List<RiskStudentRow> Students { get; set; } = new();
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
    public List<AdminGroupLoad> Load { get; set; } = new();
}

public class AdminSubjectsViewModel
{
    public List<AdminSubjectRow> Rows { get; set; } = new();
    public List<SelectOption> Teachers { get; set; } = new();
    public List<string> Specialties { get; set; } = new();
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
    public Dictionary<int, List<string>> Problems { get; set; } = new();
    public Dictionary<int, (string Specialty, int Course)> GroupInfo { get; set; } = new();
    public int TotalStudents { get; set; }
    public RiskSettings Settings { get; set; } = null!;
}

public class ThresholdsInput
{
    [System.ComponentModel.DataAnnotations.Range(1, 100, ErrorMessage = "Укажите число от 1 до 100")]
    public decimal MaxAbsencePercent { get; set; }

    [System.ComponentModel.DataAnnotations.Range(2, 5, ErrorMessage = "Укажите число от 2 до 5")]
    public decimal MinAverageGrade { get; set; }

    [System.ComponentModel.DataAnnotations.Range(0, 50, ErrorMessage = "Укажите число от 0 до 50")]
    public int MaxUnsatisfactoryGrades { get; set; }

    public StudentJournal.Models.RiskPeriod Period { get; set; }
}
