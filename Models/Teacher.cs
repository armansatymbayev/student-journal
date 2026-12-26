namespace StudentJournal.Models;

public class Teacher
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public string? Position { get; set; }
    public string? Department { get; set; }
    public bool OnLeave { get; set; }

    public ICollection<TeachingAssignment> TeachingAssignments { get; set; } = new List<TeachingAssignment>();
    public ICollection<Group> CuratedGroups { get; set; } = new List<Group>();
}
