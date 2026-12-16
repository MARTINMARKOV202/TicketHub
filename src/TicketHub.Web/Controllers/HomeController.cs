using Microsoft.AspNetCore.Mvc;
using TicketHub.Services.Tickets;
using TicketHub.Web.Infrastructure;
using TicketHub.Web.Models;

namespace TicketHub.Web.Controllers;

/// <summary>Начална страница. Служителите се пренасочват към работното табло.</summary>
public class HomeController : Controller
{
    private readonly ITicketService _tickets;
    private readonly TimeProvider _clock;

    public HomeController(ITicketService tickets, TimeProvider clock)
    {
        _tickets = tickets;
        _clock = clock;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.Identity?.IsAuthenticated == true && User.IsStaff())
        {
            return RedirectToAction("Index", "Dashboard");
        }

        var model = new HomeViewModel
        {
            NowUtc = _clock.GetUtcNow().UtcDateTime
        };

        if (User.Identity?.IsAuthenticated == true)
        {
            model.MyTickets = await _tickets.SearchAsync(new TicketQuery { Sort = "updated" }, User.ToActor(), ct);
        }

        return View(model);
    }
}
