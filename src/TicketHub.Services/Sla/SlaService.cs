using Microsoft.Extensions.Options;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;

namespace TicketHub.Services.Sla;

/// <summary>
/// Бизнес логиката за SLA: изчисляване на сроковете, пауза и продължаване,
/// и оценка дали заявката е в срок.
/// </summary>
public interface ISlaService
{
    /// <summary>Задава сроковете за първа реакция и решаване на нова заявка.</summary>
    void ApplyPolicy(Ticket ticket, SlaPolicy policy, DateTime nowUtc);

    /// <summary>Спира SLA часовника (статус „Чака заявителя“).</summary>
    void Pause(Ticket ticket, DateTime nowUtc);

    /// <summary>Пуска отново SLA часовника и измества срока за решаване с времето на паузата.</summary>
    void Resume(Ticket ticket, SlaPolicy policy, DateTime nowUtc);

    /// <summary>При повторно отваряне заявката получава нов срок за решаване.</summary>
    void RestartResolution(Ticket ticket, SlaPolicy policy, DateTime nowUtc);

    SlaState EvaluateFirstResponse(Ticket ticket, DateTime nowUtc);

    SlaState EvaluateResolution(Ticket ticket, DateTime nowUtc);
}

public class SlaService : ISlaService
{
    private readonly ISlaStrategyFactory _strategies;
    private readonly SlaOptions _options;

    public SlaService(ISlaStrategyFactory strategies, IOptions<SlaOptions> options)
    {
        _strategies = strategies;
        _options = options.Value;
    }

    public void ApplyPolicy(Ticket ticket, SlaPolicy policy, DateTime nowUtc)
    {
        var strategy = _strategies.For(policy);
        ticket.FirstResponseDueAt = strategy.AddMinutes(nowUtc, policy.FirstResponseMinutes);
        ticket.ResolutionDueAt = strategy.AddMinutes(nowUtc, policy.ResolutionMinutes);
        ticket.FirstResponseBreached = false;
        ticket.ResolutionBreached = false;
        ticket.SlaWarningSent = false;
    }

    public void Pause(Ticket ticket, DateTime nowUtc)
    {
        ticket.SlaPausedAt ??= nowUtc;
    }

    public void Resume(Ticket ticket, SlaPolicy policy, DateTime nowUtc)
    {
        if (ticket.SlaPausedAt is not { } pausedAt)
        {
            return;
        }

        var strategy = _strategies.For(policy);

        // Колко SLA време е оставало в момента на паузата.
        var remaining = strategy.MinutesBetween(pausedAt, ticket.ResolutionDueAt);
        ticket.ResolutionDueAt = strategy.AddMinutes(nowUtc, remaining);
        ticket.SlaPausedAt = null;
        ticket.SlaWarningSent = false;
    }

    public void RestartResolution(Ticket ticket, SlaPolicy policy, DateTime nowUtc)
    {
        var strategy = _strategies.For(policy);
        ticket.ResolutionDueAt = strategy.AddMinutes(nowUtc, policy.ResolutionMinutes);
        ticket.ResolutionBreached = false;
        ticket.SlaWarningSent = false;
        ticket.SlaPausedAt = null;
    }

    public SlaState EvaluateFirstResponse(Ticket ticket, DateTime nowUtc) =>
        Evaluate(ticket.CreatedAt, ticket.FirstResponseDueAt, ticket.FirstRespondedAt, paused: false, nowUtc);

    public SlaState EvaluateResolution(Ticket ticket, DateTime nowUtc) =>
        Evaluate(ticket.CreatedAt, ticket.ResolutionDueAt, ticket.ResolvedAt, ticket.SlaPausedAt.HasValue, nowUtc);

    private SlaState Evaluate(DateTime startUtc, DateTime dueUtc, DateTime? completedUtc, bool paused, DateTime nowUtc)
    {
        if (completedUtc is { } done)
        {
            return done <= dueUtc ? SlaState.Met : SlaState.Breached;
        }

        if (paused)
        {
            return SlaState.Paused;
        }

        if (nowUtc > dueUtc)
        {
            return SlaState.Breached;
        }

        var total = (dueUtc - startUtc).TotalMinutes;
        var left = (dueUtc - nowUtc).TotalMinutes;
        if (total > 0 && left / total * 100 < _options.AtRiskThresholdPercent)
        {
            return SlaState.AtRisk;
        }

        return SlaState.OnTrack;
    }
}
