namespace TicketHub.Data.Entities;

/// <summary>
/// Жизнен цикъл на заявка. Позволените преходи между статусите
/// са описани в TicketWorkflow (бизнес слоя).
/// </summary>
public enum TicketStatus
{
    New = 0,
    Open = 1,
    InProgress = 2,
    WaitingOnRequester = 3,
    Resolved = 4,
    Closed = 5
}

/// <summary>
/// Тип на събитие в историята на заявката.
/// </summary>
public enum TicketHistoryAction
{
    Created = 0,
    StatusChanged = 1,
    Assigned = 2,
    PriorityChanged = 3,
    CategoryChanged = 4,
    CommentAdded = 5,
    InternalNoteAdded = 6,
    AttachmentAdded = 7,
    Reopened = 8,
    FirstResponse = 9,
    SlaBreached = 10
}

public enum NotificationType
{
    Info = 0,
    TicketAssigned = 1,
    StatusChanged = 2,
    NewComment = 3,
    SlaWarning = 4,
    SlaBreached = 5
}
