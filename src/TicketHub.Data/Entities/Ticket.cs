using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// Заявка за техническа поддръжка. Пази и SLA сроковете,
/// изчислени при създаването ѝ, както и кога реално е отговорено.
/// Всички дати са в UTC.
/// </summary>
public class Ticket
{
    public int Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    public TicketStatus Status { get; set; } = TicketStatus.New;

    public int CategoryId { get; set; }

    public Category Category { get; set; } = null!;

    public int PriorityId { get; set; }

    public Priority Priority { get; set; } = null!;

    [Required]
    public string RequesterId { get; set; } = string.Empty;

    public ApplicationUser Requester { get; set; } = null!;

    public string? AssigneeId { get; set; }

    public ApplicationUser? Assignee { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // --- SLA ---

    public DateTime FirstResponseDueAt { get; set; }

    public DateTime ResolutionDueAt { get; set; }

    public DateTime? FirstRespondedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    /// <summary>Момент, в който SLA часовникът е спрян (статус „Чака заявителя“).</summary>
    public DateTime? SlaPausedAt { get; set; }

    public bool FirstResponseBreached { get; set; }

    public bool ResolutionBreached { get; set; }

    /// <summary>Изпратено ли е вече предупреждение, че срокът наближава.</summary>
    public bool SlaWarningSent { get; set; }

    public int ReopenCount { get; set; }

    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();

    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();

    public ICollection<TicketHistory> History { get; set; } = new List<TicketHistory>();
}
