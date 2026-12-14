using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Data.Entities;

namespace TicketHub.Services.Notifications;

public record NotificationDto(int Id, int? TicketId, NotificationType Type, string Message, bool IsRead, DateTime CreatedAt);

/// <summary>
/// Известия в приложението. Записват се в базата и се показват в менюто (камбанката).
/// </summary>
public interface INotificationService
{
    /// <summary>Добавя известие към контекста. Записва се заедно с останалите промени (SaveChanges).</summary>
    void Queue(string userId, NotificationType type, string message, int? ticketId = null);

    Task<IReadOnlyList<NotificationDto>> GetForUserAsync(string userId, int take = 50, CancellationToken ct = default);

    Task<int> CountUnreadAsync(string userId, CancellationToken ct = default);

    Task MarkReadAsync(string userId, int notificationId, CancellationToken ct = default);

    Task MarkAllReadAsync(string userId, CancellationToken ct = default);
}

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _clock;

    public NotificationService(ApplicationDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public void Queue(string userId, NotificationType type, string message, int? ticketId = null)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return;
        }

        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Type = type,
            Message = message.Length > 300 ? message[..297] + "..." : message,
            TicketId = ticketId,
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        });
    }

    public async Task<IReadOnlyList<NotificationDto>> GetForUserAsync(string userId, int take = 50, CancellationToken ct = default) =>
        await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(take)
            .Select(n => new NotificationDto(n.Id, n.TicketId, n.Type, n.Message, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);

    public Task<int> CountUnreadAsync(string userId, CancellationToken ct = default) =>
        _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task MarkReadAsync(string userId, int notificationId, CancellationToken ct = default)
    {
        // Филтърът по UserId гарантира, че потребител не може да маркира чуждо известие.
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);

        if (notification is { IsRead: false })
        {
            notification.IsRead = true;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task MarkAllReadAsync(string userId, CancellationToken ct = default)
    {
        var unread = await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        foreach (var n in unread)
        {
            n.IsRead = true;
        }

        await _db.SaveChangesAsync(ct);
    }
}
