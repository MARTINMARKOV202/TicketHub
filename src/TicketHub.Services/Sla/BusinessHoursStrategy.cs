namespace TicketHub.Services.Sla;

/// <summary>
/// Стратегия „работно време“: броят се само минутите от понеделник до петък
/// в рамките на работния ден (по подразбиране 09:00–18:00, българско време).
/// </summary>
public class BusinessHoursStrategy : ISlaCalculationStrategy
{
    private readonly TimeSpan _dayStart;
    private readonly TimeSpan _dayEnd;
    private readonly TimeZoneInfo _timeZone;

    public BusinessHoursStrategy(TimeSpan dayStart, TimeSpan dayEnd, TimeZoneInfo timeZone)
    {
        if (dayEnd <= dayStart)
        {
            throw new ArgumentException("Краят на работния ден трябва да е след началото му.");
        }

        _dayStart = dayStart;
        _dayEnd = dayEnd;
        _timeZone = timeZone;
    }

    public DateTime AddMinutes(DateTime startUtc, int minutes)
    {
        if (minutes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minutes), "Минутите не могат да са отрицателни.");
        }

        var local = ToLocal(startUtc);
        double remaining = minutes;

        while (true)
        {
            // Почивен ден или след края на работния ден -> началото на следващия работен ден.
            if (!IsWorkingDay(local) || local.TimeOfDay >= _dayEnd)
            {
                local = NextWorkingDayStart(local);
                continue;
            }

            // Преди началото на работния ден -> началото на работния ден.
            if (local.TimeOfDay < _dayStart)
            {
                local = local.Date + _dayStart;
            }

            var available = (_dayEnd - local.TimeOfDay).TotalMinutes;
            if (remaining <= available)
            {
                return ToUtc(local.AddMinutes(remaining));
            }

            remaining -= available;
            local = NextWorkingDayStart(local);
        }
    }

    public int MinutesBetween(DateTime fromUtc, DateTime toUtc)
    {
        if (toUtc <= fromUtc)
        {
            return 0;
        }

        var from = ToLocal(fromUtc);
        var to = ToLocal(toUtc);
        double total = 0;

        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            if (!IsWorkingDay(day))
            {
                continue;
            }

            var windowStart = day + _dayStart;
            var windowEnd = day + _dayEnd;
            var start = from > windowStart ? from : windowStart;
            var end = to < windowEnd ? to : windowEnd;

            if (end > start)
            {
                total += (end - start).TotalMinutes;
            }
        }

        return (int)Math.Floor(total);
    }

    private static bool IsWorkingDay(DateTime local) =>
        local.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    private DateTime NextWorkingDayStart(DateTime local)
    {
        var next = local.Date.AddDays(1);
        while (!IsWorkingDay(next))
        {
            next = next.AddDays(1);
        }

        return next + _dayStart;
    }

    private DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeZone);

    private DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), _timeZone);
}
