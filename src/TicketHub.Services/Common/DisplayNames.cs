using TicketHub.Data;
using TicketHub.Data.Entities;

namespace TicketHub.Services.Common;

/// <summary>
/// Помощен клас с текстовете на български за статуси, роли и събития.
/// </summary>
public static class DisplayNames
{
    public static string Status(TicketStatus status) => status switch
    {
        TicketStatus.New => "Нова",
        TicketStatus.Open => "Отворена",
        TicketStatus.InProgress => "В процес",
        TicketStatus.WaitingOnRequester => "Чака заявителя",
        TicketStatus.Resolved => "Решена",
        TicketStatus.Closed => "Затворена",
        _ => status.ToString()
    };

    public static string Role(string role) => role switch
    {
        Roles.Requester => "Заявител",
        Roles.Agent => "Служител по поддръжката",
        Roles.Admin => "Администратор",
        _ => role
    };

    public static string HistoryAction(TicketHistoryAction action) => action switch
    {
        TicketHistoryAction.Created => "Заявката е създадена",
        TicketHistoryAction.StatusChanged => "Промяна на статус",
        TicketHistoryAction.Assigned => "Разпределена към",
        TicketHistoryAction.PriorityChanged => "Промяна на приоритет",
        TicketHistoryAction.CategoryChanged => "Промяна на категория",
        TicketHistoryAction.CommentAdded => "Добавена публична бележка",
        TicketHistoryAction.InternalNoteAdded => "Добавена вътрешна бележка",
        TicketHistoryAction.AttachmentAdded => "Прикачен файл",
        TicketHistoryAction.Reopened => "Заявката е отворена повторно",
        TicketHistoryAction.FirstResponse => "Първа реакция",
        TicketHistoryAction.SlaBreached => "Нарушен SLA срок",
        _ => action.ToString()
    };

    public static string SlaState(SlaState state) => state switch
    {
        Common.SlaState.OnTrack => "В срок",
        Common.SlaState.AtRisk => "Наближава срокът",
        Common.SlaState.Breached => "Просрочена",
        Common.SlaState.Met => "Изпълнен",
        Common.SlaState.Paused => "На пауза",
        _ => state.ToString()
    };
}

/// <summary>Състояние на SLA срок към даден момент.</summary>
public enum SlaState
{
    OnTrack,
    AtRisk,
    Breached,
    Met,
    Paused
}
