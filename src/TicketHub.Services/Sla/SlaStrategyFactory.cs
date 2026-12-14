using Microsoft.Extensions.Options;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;

namespace TicketHub.Services.Sla;

/// <summary>
/// Избира подходящата стратегия за дадено SLA правило
/// (Factory, който работи заедно със Strategy).
/// </summary>
public interface ISlaStrategyFactory
{
    ISlaCalculationStrategy For(SlaPolicy policy);
}

public class SlaStrategyFactory : ISlaStrategyFactory
{
    private readonly ISlaCalculationStrategy _calendar = new CalendarTimeStrategy();
    private readonly ISlaCalculationStrategy _businessHours;

    public SlaStrategyFactory(IOptions<SlaOptions> options)
    {
        var o = options.Value;
        _businessHours = new BusinessHoursStrategy(o.BusinessDayStart, o.BusinessDayEnd, ResolveTimeZone(o.TimeZoneId));
    }

    public ISlaCalculationStrategy For(SlaPolicy policy) =>
        policy.BusinessHoursOnly ? _businessHours : _calendar;

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
