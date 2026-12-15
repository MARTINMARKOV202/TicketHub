using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TicketHub.Web.Models;

namespace TicketHub.Web.Controllers;

/// <summary>
/// Персонализирани страници за грешки: 400, 403, 404, 429 и 500.
/// Извиква се от UseStatusCodePagesWithReExecute и UseExceptionHandler.
/// </summary>
[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorController : Controller
{
    private readonly ILogger<ErrorController> _logger;

    public ErrorController(ILogger<ErrorController> logger)
    {
        _logger = logger;
    }

    [Route("Error/{statusCode:int}")]
    [IgnoreAntiforgeryToken]
    public IActionResult Index(int statusCode)
    {
        if (statusCode == 500)
        {
            var exception = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
            if (exception is not null)
            {
                _logger.LogError(exception.Error, "Необработена грешка при {Path}", exception.Path);
            }
        }

        var model = statusCode switch
        {
            400 => Build(400, "Невалидна заявка", "Изпратените данни не могат да бъдат обработени. Опитайте отново."),
            403 => Build(403, "Нямате достъп", "Нямате права да отворите тази страница. Ако смятате, че това е грешка, свържете се с администратор."),
            404 => Build(404, "Страницата не е намерена", "Страницата или записът, който търсите, не съществува или е преместен."),
            429 => Build(429, "Твърде много опити", "Направихте твърде много опити за кратко време. Изчакайте минута и опитайте отново."),
            _ => Build(500, "Нещо се обърка", "Възникна неочаквана грешка. Опитайте отново след малко. Ако проблемът продължи, подайте заявка.")
        };

        Response.StatusCode = model.StatusCode;
        var view = model.StatusCode switch
        {
            403 => "AccessDenied",
            404 => "NotFound",
            _ => "Error"
        };

        return View(view, model);
    }

    private ErrorViewModel Build(int code, string title, string message) => new()
    {
        StatusCode = code,
        Title = title,
        Message = message,
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
    };
}
