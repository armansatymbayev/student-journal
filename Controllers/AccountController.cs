using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using StudentJournal.Models;
using StudentJournal.Services;
using StudentJournal.ViewModels;

namespace StudentJournal.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _emailSender = emailSender;
    }

    // ---------- Вход ----------

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // Вход по email или по логину (имени пользователя)
        var user = await _userManager.FindByEmailAsync(model.Login)
                   ?? await _userManager.FindByNameAsync(model.Login);

        if (user is null)
            return InvalidCredentials(model);

        if (!user.IsActive)
        {
            ModelState.AddModelError(nameof(model.Login),
                "Учётная запись заблокирована. Обратитесь к администратору колледжа.");
            ViewData["AccountBlocked"] = true; // кнопка «Войти» неактивна, пока логин не изменят
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);
            return RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(nameof(model.Password),
                "Слишком много неудачных попыток. Попробуйте через 10 минут.");
            ViewData["LoginInvalid"] = true;
            return View(model);
        }

        return InvalidCredentials(model);
    }

    private IActionResult InvalidCredentials(LoginViewModel model)
    {
        ModelState.AddModelError(nameof(model.Password),
            "Неверный логин или пароль. Проверьте данные и попробуйте снова.");
        ViewData["LoginInvalid"] = true; // подсветить красным и поле логина
        return View("Login", model);
    }

    // ---------- Вход через Google ----------
    // Самостоятельной регистрации нет: войти можно только в учётную запись,
    // которую уже создал администратор (сверяем по email из Google).

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ExternalLogin(string provider, string? returnUrl = null)
    {
        var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
        if (!schemes.Any(s => s.Name == provider))
            return LoginError("Вход через Google пока не настроен. Войдите по логину и паролю.", returnUrl);

        var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Account", new { returnUrl });
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (remoteError is not null)
            return LoginError("Не удалось войти через Google. Попробуйте ещё раз.", returnUrl);

        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info is null)
            return LoginError("Не удалось войти через Google. Попробуйте ещё раз.", returnUrl);

        // Уже привязанный Google-аккаунт
        var user = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);

        // Первый вход: ищем учётную запись по email и привязываем Google
        if (user is null)
        {
            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            if (!string.IsNullOrEmpty(email))
                user = await _userManager.FindByEmailAsync(email);
            if (user is null)
                return LoginError("Этот Google-аккаунт не привязан к учётной записи. Обратитесь к администратору.", returnUrl);
            await _userManager.AddLoginAsync(user, info);
        }

        if (!user.IsActive)
        {
            var model = new LoginViewModel { Login = user.Email ?? string.Empty, ReturnUrl = returnUrl };
            ModelState.AddModelError(nameof(model.Login),
                "Учётная запись заблокирована. Обратитесь к администратору колледжа.");
            ViewData["AccountBlocked"] = true;
            return View(nameof(Login), model);
        }

        await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
        user.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    private IActionResult LoginError(string message, string? returnUrl)
    {
        var model = new LoginViewModel { ReturnUrl = returnUrl };
        ModelState.AddModelError(nameof(model.Password), message);
        return View(nameof(Login), model);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // ---------- Восстановление пароля ----------

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword(string? email = null)
        => View(new ForgotPasswordViewModel { Email = email ?? string.Empty });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        await SendResetLinkAsync(model.Email);
        return RedirectToAction(nameof(ForgotPasswordConfirmation), new { email = model.Email });
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation(string? email, bool resent = false)
    {
        ViewData["Email"] = email;
        ViewData["Resent"] = resent;
        return View();
    }

    /// <summary>Кнопка «Отправить снова» на экране «Проверьте почту».</summary>
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendResetLink(string email)
    {
        if (!string.IsNullOrWhiteSpace(email))
            await SendResetLinkAsync(email);
        return RedirectToAction(nameof(ForgotPasswordConfirmation), new { email, resent = true });
    }

    private async Task SendResetLinkAsync(string email)
    {
        var user = await _userManager.FindByEmailAsync(email);
        // Не сообщаем, существует ли такой email, — чтобы нельзя было перебирать адреса.
        if (user is null || !user.IsActive)
            return;

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = Url.Action(nameof(ResetPassword), "Account",
            new { email = user.Email, token = encoded }, Request.Scheme)!;
        var logo = $"{Request.Scheme}://{Request.Host}{Url.Content("~/img/logo-mark.png")}";

        await _emailSender.SendAsync(user.Email!, "Восстановление пароля",
            EmailTemplates.PasswordReset(user.FirstName, link, logo));
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token))
            return RedirectToAction(nameof(Login));

        // Сразу проверяем ссылку, чтобы не заставлять вводить пароль по устаревшей
        var user = await _userManager.FindByEmailAsync(email);
        var decoded = TryDecode(token);
        if (user is null || decoded is null || !await _userManager.VerifyUserTokenAsync(
                user, _userManager.Options.Tokens.PasswordResetTokenProvider,
                UserManager<ApplicationUser>.ResetPasswordTokenPurpose, decoded))
        {
            return View("ResetPasswordExpired");
        }

        return View(new ResetPasswordViewModel { Email = email, Token = token });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        var token = TryDecode(model.Token);
        if (user is null || token is null)
            return View("ResetPasswordExpired");

        var result = await _userManager.ResetPasswordAsync(user, token, model.Password);
        if (result.Succeeded)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
            await _userManager.SetLockoutEndDateAsync(user, null);
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        if (result.Errors.Any(e => e.Code == "InvalidToken"))
            return View("ResetPasswordExpired");

        // Слабый пароль — показываем под полем, правила подсвечиваются на странице
        ModelState.AddModelError(nameof(model.Password),
            "Пароль слишком простой. Выполните все требования ниже.");
        return View(model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPasswordConfirmation() => View();

    private static string? TryDecode(string token)
    {
        try { return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token)); }
        catch (FormatException) { return null; }
    }
}
