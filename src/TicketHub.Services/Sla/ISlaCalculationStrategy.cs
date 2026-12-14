namespace TicketHub.Services.Sla;

/// <summary>
/// Design Pattern „Strategy“: различни начини за броене на SLA време.
/// Услугата SlaService не знае как точно се брои времето – тя само избира
/// стратегия според SLA правилото и я използва.
/// </summary>
public interface ISlaCalculationStrategy
{
    /// <summary>Връща момента (UTC), който е <paramref name="minutes"/> минути „SLA време“ след <paramref name="startUtc"/>.</summary>
    DateTime AddMinutes(DateTime startUtc, int minutes);

    /// <summary>Колко минути „SLA време“ има между двата момента (UTC).</summary>
    int MinutesBetween(DateTime fromUtc, DateTime toUtc);
}
