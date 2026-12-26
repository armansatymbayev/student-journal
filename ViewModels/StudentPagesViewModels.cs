using System.ComponentModel.DataAnnotations;

namespace StudentJournal.ViewModels;

public record SelectOption(string Value, string Label);

// ---------- Мои оценки ----------
public record SubjectGradeRow(int SubjectId, string Subject, string Teacher, List<int> Grades,
    decimal? Average, int Absences, int ExcusedAbsences, Models.ControlType Control);

public class StudentGradesViewModel
{
    public string Subtitle { get; set; } = "";
    public decimal? AverageGrade { get; set; }
    public int SubjectCount { get; set; }
    public int Unsatisfactory { get; set; }

    public string Semester { get; set; } = "";
    public string Control { get; set; } = "";
    public string Query { get; set; } = "";
    public List<SelectOption> Semesters { get; set; } = new();
    public List<SelectOption> Controls { get; set; } = new();
    public List<SubjectGradeRow> Rows { get; set; } = new();
    public int GroupId { get; set; }
}

// ---------- Оценки по дисциплине ----------
public record GradeEntryRow(string Date, string Type, string Topic, int Value, string Comment);

public class StudentSubjectViewModel
{
    public int SubjectId { get; set; }
    public string Subject { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public decimal? Average { get; set; }
    public int Absences { get; set; }
    public int ExcusedAbsences { get; set; }
    public string GroupName { get; set; } = "";
    public List<GradeEntryRow> Entries { get; set; } = new();
}

// ---------- Посещаемость ----------
public record AbsenceRow(string Date, string Subject, string Pair, string Mark, string Tone, string Reason, string SubjectKey = "");

public class StudentAttendanceViewModel
{
    public string Month { get; set; } = "";
    public string MonthLabel { get; set; } = "";
    public string MonthLower { get; set; } = "";
    public decimal? Percent { get; set; }
    public int Absences { get; set; }
    public int ExcusedAbsences { get; set; }
    public int Late { get; set; }

    public int? SubjectId { get; set; }
    public string Mark { get; set; } = "";
    public List<SelectOption> Months { get; set; } = new();
    public List<SelectOption> Subjects { get; set; } = new();
    public List<SelectOption> Marks { get; set; } = new();
    public List<AbsenceRow> Rows { get; set; } = new();
}

// ---------- Расписание ----------
public record ScheduleLesson(string Subject, string Details, int Id, bool CanDelete);

public class ScheduleDay
{
    public string Short { get; set; } = "";
    public string Long { get; set; } = "";
    public bool IsToday { get; set; }
    public Dictionary<int, List<ScheduleLesson>> ByPair { get; set; } = new();
}

public class StudentScheduleViewModel
{
    public int Week { get; set; }
    public string WeekLabel { get; set; } = "";
    public string PrevUrl { get; set; } = "#";
    public string TodayUrl { get; set; } = "#";
    public string NextUrl { get; set; } = "#";
    public List<int> Pairs { get; set; } = new();
    public Dictionary<int, string> PairTimes { get; set; } = new();
    public List<ScheduleDay> Days { get; set; } = new();
}

// ---------- Профиль ----------
public class StudentProfileViewModel
{
    public string FullName { get; set; } = "";
    public string Group { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool NotifyLessons { get; set; } = true;
    public bool NotifyGrades { get; set; } = true;
    public bool NotifyAbsences { get; set; } = true;
}

public class ProfileInput
{
    [StringLength(30, ErrorMessage = "Слишком длинный номер")]
    public string? Phone { get; set; }
    public bool NotifyLessons { get; set; }
    public bool NotifyGrades { get; set; }
    public bool NotifyAbsences { get; set; }
}


public class ChangePasswordInput
{
    [Required(ErrorMessage = "Введите текущий пароль")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Введите новый пароль")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Повторите новый пароль")]
    [Compare(nameof(NewPassword), ErrorMessage = "Пароли не совпадают")]
    public string ConfirmPassword { get; set; } = "";
}

// ---------- Профиль администратора и преподавателя ----------
public class StaffProfileViewModel
{
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
}

public class StaffProfileInput
{
    [StringLength(30, ErrorMessage = "Слишком длинный номер")]
    public string? Phone { get; set; }
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmPassword { get; set; }
}
