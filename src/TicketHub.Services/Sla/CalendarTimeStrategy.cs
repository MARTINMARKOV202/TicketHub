namespace TicketHub.Services.Sla;

/// <summary>
/// Стратегия 24/7: всяка минута се брои (за критични заявки).
/// </summary>
public class CalendarTimeStrategy : ISlaCalculationStrategy
{
    public DateTime AddMinutes(DateTime startUtc, int minutes)
    {
        if (minutes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minutes), "Минутите не могат да са отрицателни.");
        }

        return startUtc.AddMinutes(minutes);
    }

    public int MinutesBetween(DateTime fromUtc, DateTime toUtc)
    {
        if (toUtc <= fromUtc)
        {
            return 0;
        }

        return (int)Math.Floor((toUtc - fromUtc).TotalMinutes);
    }
}
