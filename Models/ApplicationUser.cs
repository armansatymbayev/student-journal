using Microsoft.AspNetCore.Identity;

namespace StudentJournal.Models;

/// <summary>Учётная запись пользователя (расширяет стандартного пользователя ASP.NET Identity).</summary>
public class ApplicationUser : IdentityUser
{
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }

    /// <summary>Отключённый пользователь не может войти в систему.</summary>
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }

    // Настройки уведомлений (страница «Профиль»)
    public bool NotifyLessons { get; set; } = true;
    public bool NotifyGrades { get; set; } = true;
    public bool NotifyAbsences { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string FullName => string.IsNullOrWhiteSpace(MiddleName)
        ? $"{LastName} {FirstName}"
        : $"{LastName} {FirstName} {MiddleName}";
}
