namespace StudentJournal.Models;

public class Student
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public int GroupId { get; set; }
    public Group Group { get; set; } = null!;

    /// <summary>Номер зачётной книжки.</summary>
    public string? RecordBookNumber { get; set; }
    public DateOnly? EnrolledAt { get; set; }
    public string? CuratorComment { get; set; }
    public DateTime? CuratorTakenAt { get; set; }

    public ICollection<Grade> Grades { get; set; } = new List<Grade>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
}
