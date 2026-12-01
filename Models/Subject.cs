namespace StudentJournal.Models;

/// <summary>Учебная дисциплина.</summary>
public class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? TotalHours { get; set; }

    public ICollection<TeachingAssignment> TeachingAssignments { get; set; } = new List<TeachingAssignment>();
}
