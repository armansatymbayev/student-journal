namespace StudentJournal.Models;

/// <summary>Нагрузка: какой преподаватель ведёт какую дисциплину в какой группе и в каком семестре.</summary>
public class TeachingAssignment
{
    public int Id { get; set; }

    public int TeacherId { get; set; }
    public Teacher Teacher { get; set; } = null!;

    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;

    /// <summary>Учебный год, например «2025-2026».</summary>
    public string AcademicYear { get; set; } = string.Empty;
    public int Semester { get; set; }
    public LessonType LoadType { get; set; } = LessonType.Lecture;
    public int? Hours { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
