using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// Приоритет на заявка. Level определя подредбата (по-голямо = по-спешно).
/// Всеки приоритет има точно едно SLA правило.
/// </summary>
public class Priority
{
    public int Id { get; set; }

    [Required]
    [MaxLength(40)]
    public string Name { get; set; } = string.Empty;

    public int Level { get; set; }

    [Required]
    [MaxLength(7)]
    public string ColorHex { get; set; } = "#6c757d";

    public bool IsActive { get; set; } = true;

    public SlaPolicy? SlaPolicy { get; set; }

    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
