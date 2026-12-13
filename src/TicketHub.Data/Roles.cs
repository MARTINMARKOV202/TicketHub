namespace TicketHub.Data;

/// <summary>
/// Имената на трите роли в системата.
/// </summary>
public static class Roles
{
    /// <summary>Заявител – подава и следи своите заявки.</summary>
    public const string Requester = "Requester";

    /// <summary>Служител по поддръжката – обработва заявки.</summary>
    public const string Agent = "Agent";

    /// <summary>Администратор – управлява настройките и потребителите.</summary>
    public const string Admin = "Admin";

    /// <summary>Роли с достъп до работното табло (служители и администратори).</summary>
    public const string Staff = Agent + "," + Admin;

    public static readonly string[] All = { Requester, Agent, Admin };
}
