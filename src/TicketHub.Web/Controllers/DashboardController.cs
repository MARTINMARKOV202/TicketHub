using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketHub.Data;
using TicketHub.Services.Tickets;
using TicketHub.Web.Infrastructure;
using TicketHub.Web.Models;

namespace TicketHub.Web.Controllers;

/// <summary>Работно табло на служителите по поддръжката.</summary>
[Authorize(Roles = Roles.Staff)]
public class DashboardController : Controller
{
    private readonly ITicketService _tickets;
    private readonly TimeProvider _clock;

    public DashboardController(ITicketService tickets, TimeProvider clock)
    {
        _tickets = tickets;
        _clock = clock;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = new DashboardViewModel
        {
            Stats = await _tickets.GetDashboardAsync(User.ToActor(), ct),
            NowUtc = _clock.GetUtcNow().UtcDateTime,
            UserName = User.Identity?.Name ?? string.Empty
        };

        return View(model);
    }
}
