namespace StudentJournal.Models;

public enum LessonType
{
    Lecture = 0,
    Practice = 1,
    Lab = 2,
    Test = 3,
    Exam = 4
}

/// <summary>Проведённое занятие (одна колонка в журнале).</summary>
public class Lesson
{
    public int Id { get; set; }

    public int TeachingAssignmentId { get; set; }
    public TeachingAssignment TeachingAssignment { get; set; } = null!;

    public DateOnly Date { get; set; }
    /// <summary>Номер пары в расписании (1–6).</summary>
    public int PairNumber { get; set; }
    public string? Topic { get; set; }
    public string? Room { get; set; }
    public LessonType Type { get; set; } = LessonType.Lecture;

    public ICollection<Grade> Grades { get; set; } = new List<Grade>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
}
