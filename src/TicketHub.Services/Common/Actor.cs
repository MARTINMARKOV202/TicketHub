using TicketHub.Data;

namespace TicketHub.Services.Common;

/// <summary>
/// Кой извършва действието. Подава се от контролера към услугите,
/// за да може бизнес логиката да проверява правата без да зависи от HttpContext.
/// </summary>
public sealed record Actor(string UserId, IReadOnlyCollection<string> Roles)
{
    public bool IsAdmin => Roles.Contains(TicketHub.Data.Roles.Admin);

    public bool IsAgent => Roles.Contains(TicketHub.Data.Roles.Agent);

    /// <summary>Служител или администратор – вижда всички заявки и вътрешните бележки.</summary>
    public bool IsStaff => IsAdmin || IsAgent;

    public static Actor Requester(string userId) => new(userId, new[] { TicketHub.Data.Roles.Requester });

    public static Actor Agent(string userId) => new(userId, new[] { TicketHub.Data.Roles.Agent });

    public static Actor Admin(string userId) => new(userId, new[] { TicketHub.Data.Roles.Admin });
}
