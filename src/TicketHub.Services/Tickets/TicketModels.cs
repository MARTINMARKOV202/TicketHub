using TicketHub.Data.Entities;
using TicketHub.Services.Common;

namespace TicketHub.Services.Tickets;

/// <summary>Данни за нова заявка (идват от формата).</summary>
public class CreateTicketRequest
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int CategoryId { get; set; }

    public int PriorityId { get; set; }
}

/// <summary>Филтри за списъка със заявки.</summary>
public class TicketQuery
{
    public string? Search { get; set; }

    public TicketStatus? Status { get; set; }

    public int? CategoryId { get; set; }

    public int? PriorityId { get; set; }

    /// <summary>"mine" – разпределени към мен, "unassigned" – неразпределени, иначе всички.</summary>
    public string? Scope { get; set; }

    /// <summary>Само активни (незатворени) заявки.</summary>
    public bool ActiveOnly { get; set; }

    /// <summary>Само заявки с нарушен или наближаващ SLA срок.</summary>
    public bool SlaRiskOnly { get; set; }

    public string Sort { get; set; } = "due";

    public int Page { get; set; } = 1;
}

public record TicketListItem(
    int Id,
    string Title,
    TicketStatus Status,
    string CategoryName,
    string PriorityName,
    string PriorityColor,
    int PriorityLevel,
    string RequesterName,
    string? AssigneeName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime FirstResponseDueAt,
    DateTime ResolutionDueAt,
    SlaState FirstResponseState,
    SlaState ResolutionState);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPrevious => Page > 1;

    public bool HasNext => Page < TotalPages;
}

public record CommentDto(int Id, string AuthorName, bool AuthorIsStaff, string Body, bool IsInternal, DateTime CreatedAt);

public record AttachmentDto(int Id, string FileName, long SizeBytes, string UploadedByName, DateTime UploadedAt);

public record HistoryDto(TicketHistoryAction Action, string? UserName, string? OldValue, string? NewValue, DateTime CreatedAt);

public record UserOption(string Id, string FullName);

/// <summary>Пълната информация за една заявка, вече филтрирана според правата на потребителя.</summary>
public class TicketDetails
{
    public int Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public TicketStatus Status { get; init; }

    public int CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public int PriorityId { get; init; }

    public string PriorityName { get; init; } = string.Empty;

    public string PriorityColor { get; init; } = string.Empty;

    public string RequesterId { get; init; } = string.Empty;

    public string RequesterName { get; init; } = string.Empty;

    public string RequesterEmail { get; init; } = string.Empty;

    public string? AssigneeId { get; init; }

    public string? AssigneeName { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; init; }

    public DateTime FirstResponseDueAt { get; init; }

    public DateTime ResolutionDueAt { get; init; }

    public DateTime? FirstRespondedAt { get; init; }

    public DateTime? ResolvedAt { get; init; }

    public DateTime? ClosedAt { get; init; }

    public int ReopenCount { get; init; }

    public SlaState FirstResponseState { get; init; }

    public SlaState ResolutionState { get; init; }

    public IReadOnlyList<CommentDto> Comments { get; init; } = Array.Empty<CommentDto>();

    public IReadOnlyList<AttachmentDto> Attachments { get; init; } = Array.Empty<AttachmentDto>();

    public IReadOnlyList<HistoryDto> History { get; init; } = Array.Empty<HistoryDto>();

    public IReadOnlyList<TicketStatus> AllowedStatuses { get; init; } = Array.Empty<TicketStatus>();

    public bool CanComment { get; init; }

    public bool CanAddInternalNote { get; init; }

    public bool CanAssign { get; init; }

    public bool CanChangePriority { get; init; }
}

/// <summary>Броячи за работното табло.</summary>
public record DashboardStats(
    int Open,
    int Unassigned,
    int AssignedToMe,
    int AtRisk,
    int Breached,
    int ResolvedToday,
    IReadOnlyList<TicketListItem> MyQueue,
    IReadOnlyList<TicketListItem> UrgentQueue);
