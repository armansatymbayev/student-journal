namespace StudentJournal.Models;

public enum ControlType
{
    Exam = 0,
    Credit = 1,
    DiffCredit = 2
}

/// <summary>Учебная дисциплина.</summary>
public class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? TotalHours { get; set; }
    public string? Code { get; set; }
    public string? Specialty { get; set; }
    public ControlType ControlType { get; set; } = ControlType.Exam;
    public bool IsArchived { get; set; }
    public int? LeadTeacherId { get; set; }

    public ICollection<TeachingAssignment> TeachingAssignments { get; set; } = new List<TeachingAssignment>();
}
