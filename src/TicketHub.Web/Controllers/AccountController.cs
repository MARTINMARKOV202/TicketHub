using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;
using TicketHub.Web.Models;

namespace TicketHub.Web.Controllers;

/// <summary>Регистрация, вход, изход и профил.</summary>
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _clock;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        ApplicationDbContext db,
        TimeProvider clock,
        ILogger<AccountController> logger)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _clock = clock;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _users.FindByEmailAsync(model.Email);
        if (user is { IsActive: false })
        {
            ModelState.AddModelError(string.Empty, "Профилът ви е деактивиран. Свържете се с администратор.");
            return View(model);
        }

        var result = await _signIn.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            _logger.LogInformation("Успешен вход на {Email}", model.Email);
            HttpContext.Session.SetString("LoginAt", _clock.GetUtcNow().ToString("O"));
            return LocalRedirectOrHome(model.ReturnUrl);
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Профилът е временно заключен след няколко грешни опита. Опитайте отново след 10 минути.");
        }
        else
        {
            // Еднакво съобщение за грешен имейл и грешна парола – не издаваме кои имейли съществуват.
            ModelState.AddModelError(string.Empty, "Грешен имейл или парола.");
        }

        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            Department = string.IsNullOrWhiteSpace(model.Department) ? null : model.Department.Trim(),
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };

        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors.Where(e => e.Code != "DuplicateUserName"))
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        // Всеки нов потребител е заявител. Служители се определят от администратора.
        await _users.AddToRoleAsync(user, Roles.Requester);
        await _signIn.SignInAsync(user, isPersistent: false);
        TempData["Success"] = "Регистрацията е успешна. Добре дошли в TicketHub!";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        return View(await BuildProfileAsync(user));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            var current = await BuildProfileAsync(user);
            model.Email = current.Email;
            model.Role = current.Role;
            model.TicketCount = current.TicketCount;
            model.CreatedAt = current.CreatedAt;
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.Department = string.IsNullOrWhiteSpace(model.Department) ? null : model.Department.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        await _users.UpdateAsync(user);

        TempData["Success"] = "Профилът е обновен.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    [Authorize]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Code == "PasswordMismatch" ? nameof(model.CurrentPassword) : string.Empty, error.Description);
            }

            return View(model);
        }

        await _signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Паролата е сменена успешно.";
        return RedirectToAction(nameof(Profile));
    }

    private async Task<ProfileViewModel> BuildProfileAsync(ApplicationUser user)
    {
        var roles = await _users.GetRolesAsync(user);
        return new ProfileViewModel
        {
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            Department = user.Department,
            PhoneNumber = user.PhoneNumber,
            Role = string.Join(", ", roles.Select(DisplayNames.Role)),
            TicketCount = await _db.Tickets.CountAsync(t => t.RequesterId == user.Id),
            CreatedAt = user.CreatedAt
        };
    }

    private IActionResult LocalRedirectOrHome(string? returnUrl)
    {
        // Защита от open redirect: пренасочваме само към локални адреси.
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}
