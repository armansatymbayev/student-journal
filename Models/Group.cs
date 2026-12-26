namespace StudentJournal.Models;

/// <summary>Учебная группа, например «9-2-ПОИС-24».</summary>
public class Group
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public int Course { get; set; }
    public int? EnrollmentYear { get; set; }
    public int? Capacity { get; set; }

    /// <summary>Куратор группы — один из преподавателей.</summary>
    public int? CuratorId { get; set; }
    public Teacher? Curator { get; set; }

    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<TeachingAssignment> TeachingAssignments { get; set; } = new List<TeachingAssignment>();
}
