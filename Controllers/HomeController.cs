using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentJournal.Models;

namespace StudentJournal.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    public HomeController(UserManager<ApplicationUser> userManager) => _userManager = userManager;

    /// <summary>Главная: отправляет каждую роль на её стартовую страницу.</summary>
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(Roles.Admin))
            return RedirectToAction("Index", "AdminDashboard");
        if (User.IsInRole(Roles.Student))
            return RedirectToAction("Index", "StudentHome");

        if (User.IsInRole(Roles.Teacher))
            return RedirectToAction("Index", "Teacher");
        if (User.IsInRole(Roles.Curator))
            return RedirectToAction("Group", "Curator");

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return RedirectToAction("Login", "Account");

        ViewData["FullName"] = user.FullName;
        ViewData["Roles"] = string.Join(", ", await _userManager.GetRolesAsync(user));
        return View();
    }

    [AllowAnonymous]
    public IActionResult Error() => Content("Произошла ошибка. Попробуйте позже.");
}
