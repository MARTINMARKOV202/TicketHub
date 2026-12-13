using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// SLA правило: срок за първа реакция и срок за решаване за даден приоритет.
/// Когато BusinessHoursOnly е true, сроковете се броят само в работно време.
/// </summary>
public class SlaPolicy
{
    public int Id { get; set; }

    [Required]
    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    public int PriorityId { get; set; }

    public Priority Priority { get; set; } = null!;

    /// <summary>Срок за първа реакция в минути.</summary>
    public int FirstResponseMinutes { get; set; }

    /// <summary>Срок за решаване в минути.</summary>
    public int ResolutionMinutes { get; set; }

    public bool BusinessHoursOnly { get; set; }

    public bool IsActive { get; set; } = true;
}
