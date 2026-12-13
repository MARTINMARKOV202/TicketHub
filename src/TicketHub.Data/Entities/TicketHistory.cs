using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// Запис в историята на заявка – кой, какво и кога е променил.
/// </summary>
public class TicketHistory
{
    public int Id { get; set; }

    public int TicketId { get; set; }

    public Ticket Ticket { get; set; } = null!;

    public string? UserId { get; set; }

    public ApplicationUser? User { get; set; }

    public TicketHistoryAction Action { get; set; }

    [MaxLength(200)]
    public string? OldValue { get; set; }

    [MaxLength(200)]
    public string? NewValue { get; set; }

    public DateTime CreatedAt { get; set; }
}
