using Microsoft.AspNetCore.Mvc;
using TicketHub.Services.Notifications;
using TicketHub.Web.Infrastructure;

namespace TicketHub.Web.ViewComponents;

/// <summary>Камбанката в менюто с броя непрочетени известия.</summary>
public class NotificationBellViewComponent : ViewComponent
{
    private readonly INotificationService _notifications;

    public NotificationBellViewComponent(INotificationService notifications)
    {
        _notifications = notifications;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Content(string.Empty);
        }

        var userId = UserClaimsPrincipal.ToActor().UserId;
        var count = await _notifications.CountUnreadAsync(userId);
        return View(count);
    }
}
