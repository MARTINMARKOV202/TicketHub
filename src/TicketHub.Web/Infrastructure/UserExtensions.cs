using System.Security.Claims;
using TicketHub.Data;
using TicketHub.Services.Common;

namespace TicketHub.Web.Infrastructure;

public static class UserExtensions
{
    /// <summary>Създава Actor (кой действа) от текущия влязъл потребител.</summary>
    public static Actor ToActor(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Потребителят не е влязъл.");

        var roles = Roles.All.Where(user.IsInRole).ToArray();
        return new Actor(id, roles);
    }

    public static bool IsStaff(this ClaimsPrincipal user) =>
        user.IsInRole(Roles.Agent) || user.IsInRole(Roles.Admin);
}

/// <summary>Показване на дати в българско време (в базата всичко е в UTC).</summary>
public static class DateDisplay
{
    private static readonly TimeZoneInfo Sofia = FindZone();

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Sofia);

    public static string Format(DateTime utc) => ToLocal(utc).ToString("dd.MM.yyyy HH:mm");

    public static string Format(DateTime? utc) => utc is { } d ? Format(d) : "—";

    /// <summary>Относително време: „след 2 ч. 15 мин.“ / „преди 3 дни“.</summary>
    public static string Relative(DateTime utc, DateTime nowUtc)
    {
        var diff = utc - nowUtc;
        var future = diff > TimeSpan.Zero;
        var span = diff.Duration();

        string text;
        if (span.TotalMinutes < 1) text = "по-малко от минута";
        else if (span.TotalHours < 1) text = $"{(int)span.TotalMinutes} мин.";
        else if (span.TotalDays < 1) text = $"{(int)span.TotalHours} ч. {span.Minutes} мин.";
        else text = $"{(int)span.TotalDays} дни {span.Hours} ч.";

        return future ? $"след {text}" : $"преди {text}";
    }

    /// <summary>Минути като „4 ч.“ или „1 ден 2 ч.“ (за SLA правилата).</summary>
    public static string Duration(int minutes)
    {
        var span = TimeSpan.FromMinutes(minutes);
        var parts = new List<string>();
        if (span.Days > 0) parts.Add(span.Days == 1 ? "1 ден" : $"{span.Days} дни");
        if (span.Hours > 0) parts.Add($"{span.Hours} ч.");
        if (span.Minutes > 0) parts.Add($"{span.Minutes} мин.");
        return parts.Count == 0 ? "0 мин." : string.Join(" ", parts);
    }

    private static TimeZoneInfo FindZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
