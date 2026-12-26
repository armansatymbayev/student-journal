namespace StudentJournal.Models;

public enum RiskPeriod { Month = 0, Semester = 1, Year = 2 }

/// <summary>
/// Пороги «зоны риска». Хранится одна запись (Id = 1), администратор меняет её в настройках.
/// Студент попадает в зону риска, если нарушен хотя бы один порог.
/// </summary>
public class RiskSettings
{
    public int Id { get; set; }

    /// <summary>Максимально допустимый процент пропусков без уважительной причины.</summary>
    public decimal MaxAbsencePercent { get; set; } = 25m;

    /// <summary>Минимально допустимый средний балл.</summary>
    public decimal MinAverageGrade { get; set; } = 3.0m;

    /// <summary>Максимально допустимое количество двоек.</summary>
    public int MaxUnsatisfactoryGrades { get; set; } = 3;

    /// <summary>За какой период определяется зона риска.</summary>
    public RiskPeriod Period { get; set; } = RiskPeriod.Month;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
