using TicketHub.Data.Entities;
using TicketHub.Services.Common;

namespace TicketHub.Services.Tickets;

/// <summary>
/// Крайният автомат (state machine) на заявката: кои преходи между статуси
/// са позволени и за кого. Описан е като таблица, за да е лесно да се провери
/// и тества.
/// </summary>
public static class TicketWorkflow
{
    private static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> StaffTransitions =
        new Dictionary<TicketStatus, TicketStatus[]>
        {
            [TicketStatus.New] = new[] { TicketStatus.Open, TicketStatus.InProgress, TicketStatus.Resolved },
            [TicketStatus.Open] = new[] { TicketStatus.InProgress, TicketStatus.WaitingOnRequester, TicketStatus.Resolved },
            [TicketStatus.InProgress] = new[] { TicketStatus.Open, TicketStatus.WaitingOnRequester, TicketStatus.Resolved },
            [TicketStatus.WaitingOnRequester] = new[] { TicketStatus.InProgress, TicketStatus.Resolved },
            [TicketStatus.Resolved] = new[] { TicketStatus.Closed, TicketStatus.Open },
            [TicketStatus.Closed] = new[] { TicketStatus.Open },
        };

    private static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> RequesterTransitions =
        new Dictionary<TicketStatus, TicketStatus[]>
        {
            // Заявителят може да потвърди решението (затваряне) или да отвори заявката отново.
            [TicketStatus.Resolved] = new[] { TicketStatus.Closed, TicketStatus.Open },
            [TicketStatus.Closed] = new[] { TicketStatus.Open },
        };

    /// <summary>Статуси, в които заявката още се обработва (броят се за натоварването).</summary>
    public static readonly TicketStatus[] ActiveStatuses =
    {
        TicketStatus.New, TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingOnRequester
    };

    public static bool IsActive(TicketStatus status) => ActiveStatuses.Contains(status);

    /// <summary>Повторно отваряне е преход от „Решена“/„Затворена“ към „Отворена“.</summary>
    public static bool IsReopen(TicketStatus from, TicketStatus to) =>
        to == TicketStatus.Open && from is TicketStatus.Resolved or TicketStatus.Closed;

    public static IReadOnlyList<TicketStatus> AllowedTargets(TicketStatus from, Actor actor)
    {
        var table = actor.IsStaff ? StaffTransitions : RequesterTransitions;
        return table.TryGetValue(from, out var targets) ? targets : Array.Empty<TicketStatus>();
    }

    public static bool CanTransition(TicketStatus from, TicketStatus to, Actor actor) =>
        AllowedTargets(from, actor).Contains(to);
}
