namespace StudentJournal.Models;

/// <summary>Оценка студента за занятие (по 5-балльной шкале).</summary>
public class Grade
{
    public int Id { get; set; }

    public int LessonId { get; set; }
    public Lesson Lesson { get; set; } = null!;

    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;

    /// <summary>Значение от 2 до 5.</summary>
    public int Value { get; set; }
    public string? Comment { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
