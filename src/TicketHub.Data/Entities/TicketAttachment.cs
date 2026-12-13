using System.ComponentModel.DataAnnotations;

namespace TicketHub.Data.Entities;

/// <summary>
/// Прикачен файл. Файлът се пази на диска под случайно име (StoredFileName),
/// а оригиналното име се използва само при изтегляне.
/// </summary>
public class TicketAttachment
{
    public int Id { get; set; }

    public int TicketId { get; set; }

    public Ticket Ticket { get; set; } = null!;

    [Required]
    public string UploadedById { get; set; } = string.Empty;

    public ApplicationUser UploadedBy { get; set; } = null!;

    [Required]
    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string ContentType { get; set; } = "application/octet-stream";

    public long SizeBytes { get; set; }

    public DateTime UploadedAt { get; set; }
}
