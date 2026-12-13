using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// Категория на заявка (например „Хардуер“, „Мрежа“).
/// </summary>
public class Category
{
    public int Id { get; set; }

    [Required]
    [MaxLength(60)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();

    public ICollection<KnowledgeArticle> Articles { get; set; } = new List<KnowledgeArticle>();
}
