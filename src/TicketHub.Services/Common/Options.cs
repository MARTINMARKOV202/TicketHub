namespace TicketHub.Services.Common;

/// <summary>Настройки за изчисляване на SLA (секция "Sla" в appsettings.json).</summary>
public class SlaOptions
{
    public const string SectionName = "Sla";

    /// <summary>Начало на работния ден, например "09:00".</summary>
    public TimeSpan BusinessDayStart { get; set; } = new(9, 0, 0);

    /// <summary>Край на работния ден, например "18:00".</summary>
    public TimeSpan BusinessDayEnd { get; set; } = new(18, 0, 0);

    /// <summary>Часова зона, в която се броят работните часове.</summary>
    public string TimeZoneId { get; set; } = "Europe/Sofia";

    /// <summary>Под колко процента оставащо време заявката се смята за „в риск“.</summary>
    public int AtRiskThresholdPercent { get; set; } = 25;
}

/// <summary>Настройки за заявките (секция "Tickets").</summary>
public class TicketOptions
{
    public const string SectionName = "Tickets";

    /// <summary>Автоматично разпределяне на нови заявки към служител.</summary>
    public bool AutoAssign { get; set; } = true;

    /// <summary>Колко дни след затваряне заявителят може да отвори заявката отново.</summary>
    public int ReopenWindowDays { get; set; } = 14;

    public int PageSize { get; set; } = 15;
}

/// <summary>Настройки за прикачените файлове (секция "Attachments").</summary>
public class AttachmentOptions
{
    public const string SectionName = "Attachments";

    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

    public int MaxFilesPerUpload { get; set; } = 5;

    /// <summary>
    /// Позволени разширения. По подразбиране е празен масив, защото при четене от appsettings.json
    /// стойностите се добавят към масива (не го заменят). Ако остане празен – използва се DefaultExtensions.
    /// </summary>
    public string[] AllowedExtensions { get; set; } = Array.Empty<string>();

    public static readonly string[] DefaultExtensions =
    {
        ".png", ".jpg", ".jpeg", ".gif", ".pdf", ".txt", ".log", ".docx", ".xlsx", ".zip"
    };

    /// <summary>Папка за съхранение (извън wwwroot, за да не са публично достъпни).</summary>
    public string StoragePath { get; set; } = "App_Data/uploads";
}
