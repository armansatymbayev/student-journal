using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Models;

namespace StudentJournal.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Group> Groups => Set<Group>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<TeachingAssignment> TeachingAssignments => Set<TeachingAssignment>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<RiskSettings> RiskSettings => Set<RiskSettings>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // таблицы Identity (пользователи, роли)

        b.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.LastName).HasMaxLength(100).IsRequired();
            e.Property(u => u.FirstName).HasMaxLength(100).IsRequired();
            e.Property(u => u.MiddleName).HasMaxLength(100);
        });

        b.Entity<Group>(e =>
        {
            e.Property(g => g.Name).HasMaxLength(50).IsRequired();
            e.Property(g => g.Specialty).HasMaxLength(200);
            e.HasIndex(g => g.Name).IsUnique();
            e.HasOne(g => g.Curator)
             .WithMany(t => t.CuratedGroups)
             .HasForeignKey(g => g.CuratorId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Student>(e =>
        {
            e.HasIndex(s => s.UserId).IsUnique();
            e.Property(s => s.RecordBookNumber).HasMaxLength(30);
            e.Property(s => s.CuratorComment).HasMaxLength(1000);
            e.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Group).WithMany(g => g.Students).HasForeignKey(s => s.GroupId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Teacher>(e =>
        {
            e.HasIndex(t => t.UserId).IsUnique();
            e.Property(t => t.Position).HasMaxLength(100);
            e.Property(t => t.Department).HasMaxLength(150);
            e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Subject>(e =>
        {
            e.Property(s => s.Name).HasMaxLength(200).IsRequired();
            e.Property(s => s.Code).HasMaxLength(20);
            e.Property(s => s.Specialty).HasMaxLength(200);
            e.HasIndex(s => s.Name).IsUnique();
        });

        b.Entity<TeachingAssignment>(e =>
        {
            e.Property(a => a.AcademicYear).HasMaxLength(9).IsRequired();
            e.HasIndex(a => new { a.TeacherId, a.SubjectId, a.GroupId, a.AcademicYear, a.Semester }).IsUnique();
            e.HasOne(a => a.Teacher).WithMany(t => t.TeachingAssignments).HasForeignKey(a => a.TeacherId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Subject).WithMany(s => s.TeachingAssignments).HasForeignKey(a => a.SubjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Group).WithMany(g => g.TeachingAssignments).HasForeignKey(a => a.GroupId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Lesson>(e =>
        {
            e.Property(l => l.Topic).HasMaxLength(300);
            e.Property(l => l.Room).HasMaxLength(20);
            e.HasIndex(l => new { l.TeachingAssignmentId, l.Date, l.PairNumber }).IsUnique();
            e.HasOne(l => l.TeachingAssignment).WithMany(a => a.Lessons).HasForeignKey(l => l.TeachingAssignmentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Grade>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Grade_Value", "\"Value\" BETWEEN 2 AND 5"));
            e.Property(g => g.Comment).HasMaxLength(300);
            e.HasIndex(g => new { g.LessonId, g.StudentId }).IsUnique(); // одна оценка на студента за занятие
            e.HasOne(g => g.Lesson).WithMany(l => l.Grades).HasForeignKey(g => g.LessonId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(g => g.Student).WithMany(s => s.Grades).HasForeignKey(g => g.StudentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Attendance>(e =>
        {
            e.Property(a => a.Document).HasMaxLength(100);
            e.HasIndex(a => new { a.LessonId, a.StudentId }).IsUnique();
            e.HasOne(a => a.Lesson).WithMany(l => l.Attendances).HasForeignKey(a => a.LessonId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Student).WithMany(s => s.Attendances).HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RiskSettings>(e =>
        {
            e.Property(r => r.MaxAbsencePercent).HasPrecision(5, 2);
            e.Property(r => r.MinAverageGrade).HasPrecision(3, 2);
            e.HasData(new RiskSettings
            {
                Id = 1,
                MaxAbsencePercent = 25m,
                MinAverageGrade = 3.0m,
                MaxUnsatisfactoryGrades = 3,
                UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            });
        });
    }
}
