namespace StudentJournal.Models;

public enum AttendanceStatus
{
    Present = 0,
    Absent = 1,          // пропуск без уважительной причины
    ExcusedAbsent = 2,   // пропуск по уважительной причине
    Late = 3
}

/// <summary>Отметка посещаемости студента на занятии.</summary>
public class Attendance
{
    public int Id { get; set; }

    public int LessonId { get; set; }
    public Lesson Lesson { get; set; } = null!;

    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public string? Document { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
