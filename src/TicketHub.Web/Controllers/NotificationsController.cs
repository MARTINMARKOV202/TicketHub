using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketHub.Services.Notifications;
using TicketHub.Web.Infrastructure;

namespace TicketHub.Web.Controllers;

/// <summary>Известия на текущия потребител.</summary>
[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications)
    {
        _notifications = notifications;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var items = await _notifications.GetForUserAsync(User.ToActor().UserId, 100, ct);
        return View(items);
    }

    /// <summary>Отваря свързаната заявка и маркира известието като прочетено.</summary>
    [HttpPost]
    public async Task<IActionResult> Open(int id, int? ticketId, CancellationToken ct)
    {
        await _notifications.MarkReadAsync(User.ToActor().UserId, id, ct);
        return ticketId is { } tid
            ? RedirectToAction("Details", "Tickets", new { id = tid })
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await _notifications.MarkAllReadAsync(User.ToActor().UserId, ct);
        TempData["Success"] = "Всички известия са маркирани като прочетени.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>AJAX: брой непрочетени (за значката в менюто).</summary>
    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken ct) =>
        Json(new { count = await _notifications.CountUnreadAsync(User.ToActor().UserId, ct) });
}
