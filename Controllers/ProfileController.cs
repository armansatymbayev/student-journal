using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;
using StudentJournal.ViewModels;

namespace StudentJournal.Controllers;

/// <summary>Профиль администратора и преподавателя. У студента своя страница в StudentPagesController.</summary>
[Authorize]
[Route("profile")]
public class ProfileController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public ProfileController(UserManager<ApplicationUser> userManager) => _userManager = userManager;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(Roles.Student)) return RedirectToAction("Profile", "StudentPages");
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Forbid();
        return View(Build(user, user.PhoneNumber));
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(StaffProfileInput input)
    {
        if (User.IsInRole(Roles.Student)) return Forbid();
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Forbid();

        var changePassword = !string.IsNullOrEmpty(input.CurrentPassword)
            || !string.IsNullOrEmpty(input.NewPassword)
            || !string.IsNullOrEmpty(input.ConfirmPassword);

        if (changePassword)
        {
            if (string.IsNullOrEmpty(input.CurrentPassword)) ModelState.AddModelError(string.Empty, "Введите текущий пароль");
            if (string.IsNullOrEmpty(input.NewPassword)) ModelState.AddModelError(string.Empty, "Введите новый пароль");
            else if (input.NewPassword != input.ConfirmPassword) ModelState.AddModelError(string.Empty, "Пароли не совпадают");
        }
        if (!ModelState.IsValid) return View(Build(user, input.Phone));

        if (changePassword)
        {
            var result = await _userManager.ChangePasswordAsync(user, input.CurrentPassword!, input.NewPassword!);
            if (!result.Succeeded)
            {
                foreach (var e in result.Errors)
                    ModelState.AddModelError(string.Empty, PasswordError(e));
                return View(Build(user, input.Phone));
            }
        }

        user.PhoneNumber = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        await _userManager.UpdateAsync(user);
        TempData["Saved"] = changePassword ? "Изменения сохранены, пароль изменён" : "Изменения сохранены";
        return RedirectToAction(nameof(Index));
    }

    private static string PasswordError(IdentityError e) => e.Code switch
    {
        "PasswordMismatch" => "Текущий пароль указан неверно",
        "PasswordTooShort" => "Пароль должен быть не короче 8 символов",
        "PasswordRequiresDigit" => "Добавьте в пароль хотя бы одну цифру",
        "PasswordRequiresUpper" => "Добавьте в пароль хотя бы одну заглавную букву",
        _ => e.Description
    };

    private StaffProfileViewModel Build(ApplicationUser user, string? phone) => new()
    {
        FullName = user.FullName,
        Role = User.IsInRole(Roles.Admin) ? "Администратор"
            : User.IsInRole(Roles.Curator) ? "Преподаватель · Куратор" : "Преподаватель",
        Email = user.Email ?? "",
        Phone = phone ?? ""
    };
}
