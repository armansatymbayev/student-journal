namespace StudentJournal.Models;

/// <summary>Названия ролей системы (используются в [Authorize(Roles = ...)]).</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Teacher = "Teacher";
    public const string Curator = "Curator";
    public const string Student = "Student";

    public static readonly string[] All = { Admin, Teacher, Curator, Student };
}
