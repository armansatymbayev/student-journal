using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Services;

/// <summary>Создание и изменение учётных записей, сброс пароля.</summary>
public class UserAdminService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public UserAdminService(AppDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<List<SelectOption>> GroupOptionsAsync()
    {
        var groups = await _db.Groups.AsNoTracking().OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync();
        return groups.Select(g => new SelectOption(g.Id.ToString(), g.Name)).ToList();
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<string?> ValidateAsync(UserInput input)
    {
        if (Clean(input.LastName) is null || Clean(input.FirstName) is null) return "Укажите фамилию и имя";
        var email = Clean(input.Email);
        if (email is null || !email.Contains('@')) return "Укажите корректную почту";
        var same = await _users.FindByEmailAsync(email);
        if (same is not null && same.Id != input.Id) return "Пользователь с такой почтой уже есть";
        if (input.Role == Roles.Student && !await _db.Groups.AnyAsync(g => g.Id == input.GroupId)) return "Выберите группу";
        return null;
    }

    /// <returns>Текст ошибки или временный пароль нового пользователя.</returns>
    public async Task<(string? Error, string? Password)> CreateAsync(UserInput input)
    {
        if (input.Role != Roles.Student && input.Role != Roles.Teacher) return ("Выберите роль", null);
        input.Id = null;
        if (await ValidateAsync(input) is { } error) return (error, null);

        var email = Clean(input.Email)!;
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            LastName = Clean(input.LastName)!,
            FirstName = Clean(input.FirstName)!,
            MiddleName = Clean(input.MiddleName),
            PhoneNumber = Clean(input.Phone)
        };
        var password = NewPassword();

        await using var transaction = _db.Database.CurrentTransaction is null ? await _db.Database.BeginTransactionAsync() : null;
        var result = await _users.CreateAsync(user, password);
        if (result.Succeeded) result = await _users.AddToRoleAsync(user, input.Role);
        if (!result.Succeeded) return ("Не удалось создать пользователя. Проверьте почту.", null);

        if (input.Role == Roles.Student)
            _db.Students.Add(new Student { UserId = user.Id, GroupId = input.GroupId!.Value, RecordBookNumber = Clean(input.RecordBookNumber), EnrolledAt = input.EnrolledAt });
        else
            _db.Teachers.Add(new Teacher { UserId = user.Id, Position = Clean(input.Position), Department = Clean(input.Department) });
        await _db.SaveChangesAsync();
        if (transaction is not null) await transaction.CommitAsync();
        return (null, password);
    }

    public async Task<UserInput?> GetAsync(string id)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return null;
        var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == id);
        var teacher = await _db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == id);
        return new UserInput
        {
            Id = id,
            Role = student is not null ? Roles.Student : teacher is not null ? Roles.Teacher : "",
            LastName = user.LastName,
            FirstName = user.FirstName,
            MiddleName = user.MiddleName,
            Email = user.Email,
            GroupId = student?.GroupId,
            RecordBookNumber = student?.RecordBookNumber,
            Position = teacher?.Position,
            Department = teacher?.Department,
            OnLeave = teacher?.OnLeave ?? false,
            Active = user.IsActive,
            Phone = user.PhoneNumber,
            EnrolledAt = student?.EnrolledAt
        };
    }

    public async Task<string?> UpdateAsync(UserInput input)
    {
        var current = input.Id is null ? null : await GetAsync(input.Id);
        if (current is null) return "Пользователь не найден";
        input.Role = current.Role; // роль здесь не меняется
        if (await ValidateAsync(input) is { } error) return error;

        await using var transaction = _db.Database.CurrentTransaction is null ? await _db.Database.BeginTransactionAsync() : null;
        var user = (await _users.FindByIdAsync(input.Id!))!;
        var email = Clean(input.Email)!;
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            user.Email = email;
            user.UserName = email;
        }
        user.LastName = Clean(input.LastName)!;
        user.FirstName = Clean(input.FirstName)!;
        user.MiddleName = Clean(input.MiddleName);
        if (Clean(input.Phone) is { } phone) user.PhoneNumber = phone;
        if (!(await _users.UpdateAsync(user)).Succeeded) return "Не удалось сохранить. Проверьте почту.";

        if (input.Role == Roles.Student)
        {
            var student = await _db.Students.FirstAsync(s => s.UserId == user.Id);
            student.GroupId = input.GroupId!.Value;
            student.RecordBookNumber = Clean(input.RecordBookNumber);
        }
        else if (input.Role == Roles.Teacher)
        {
            var teacher = await _db.Teachers.FirstAsync(t => t.UserId == user.Id);
            teacher.Position = Clean(input.Position);
            teacher.Department = Clean(input.Department);
            teacher.OnLeave = input.OnLeave;
        }
        await _db.SaveChangesAsync();
        if (transaction is not null) await transaction.CommitAsync();
        return null;
    }

    public async Task<(string? Error, string? Email, string? Password)> ResetPasswordAsync(string id, string currentUserId)
    {
        if (id == currentUserId) return ("Свой пароль меняйте через «Забыли пароль?»", null, null);
        var user = await _users.FindByIdAsync(id);
        if (user is null) return ("Пользователь не найден", null, null);
        var password = NewPassword();
        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var result = await _users.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded) return ("Не удалось сбросить пароль", null, null);
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        return (null, user.Email, password);
    }

    // 10 символов без похожих друг на друга (0/O, 1/l); есть заглавная буква и цифра
    private static string NewPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnpqrstuvwxyz", digits = "23456789";
        var chars = new char[10];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        for (var i = 2; i < chars.Length; i++)
        {
            const string all = upper + lower + digits;
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }
        return new string(chars);
    }
}
