using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// Известие към потребител в приложението (камбанката в менюто).
/// </summary>
public class Notification
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    public int? TicketId { get; set; }

    public Ticket? Ticket { get; set; }

    public NotificationType Type { get; set; }

    [Required]
    [MaxLength(300)]
    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; }
}
