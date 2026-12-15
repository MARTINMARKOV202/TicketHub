using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using TicketHub.Data.Entities;
using TicketHub.Services.Tickets;

namespace TicketHub.Web.Models;

public class TicketCreateViewModel
{
    [Required(ErrorMessage = "Въведете заглавие.")]
    [StringLength(150, MinimumLength = 5, ErrorMessage = "Заглавието трябва да е между {2} и {1} символа.")]
    [Display(Name = "Заглавие")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Опишете проблема.")]
    [StringLength(4000, MinimumLength = 10, ErrorMessage = "Описанието трябва да е между {2} и {1} символа.")]
    [Display(Name = "Описание")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Изберете категория.")]
    [Range(1, int.MaxValue, ErrorMessage = "Изберете категория.")]
    [Display(Name = "Категория")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Изберете приоритет.")]
    [Range(1, int.MaxValue, ErrorMessage = "Изберете приоритет.")]
    [Display(Name = "Приоритет")]
    public int? PriorityId { get; set; }

    [Display(Name = "Прикачени файлове")]
    public List<IFormFile> Files { get; set; } = new();

    public IEnumerable<SelectListItem> Categories { get; set; } = Enumerable.Empty<SelectListItem>();

    public IEnumerable<PriorityOption> Priorities { get; set; } = Enumerable.Empty<PriorityOption>();

    public string AllowedExtensions { get; set; } = string.Empty;

    public long MaxFileSizeMb { get; set; }
}

public record PriorityOption(int Id, string Name, string Description);

public class TicketIndexViewModel
{
    public TicketQuery Query { get; set; } = new();

    public PagedResult<TicketListItem> Result { get; set; } = new(Array.Empty<TicketListItem>(), 1, 1, 0);

    public IEnumerable<SelectListItem> Categories { get; set; } = Enumerable.Empty<SelectListItem>();

    public IEnumerable<SelectListItem> Priorities { get; set; } = Enumerable.Empty<SelectListItem>();

    public bool IsStaff { get; set; }

    public DateTime NowUtc { get; set; }
}

public class TicketDetailsViewModel
{
    public TicketDetails Ticket { get; set; } = new();

    public CommentInputModel NewComment { get; set; } = new();

    public IEnumerable<SelectListItem> Assignees { get; set; } = Enumerable.Empty<SelectListItem>();

    public IEnumerable<SelectListItem> Priorities { get; set; } = Enumerable.Empty<SelectListItem>();

    public bool IsStaff { get; set; }

    public string CurrentUserId { get; set; } = string.Empty;

    public DateTime NowUtc { get; set; }

    public string AllowedExtensions { get; set; } = string.Empty;
}

public class CommentInputModel
{
    [Required(ErrorMessage = "Въведете текст на бележката.")]
    [StringLength(4000, MinimumLength = 2, ErrorMessage = "Бележката трябва да е между {2} и {1} символа.")]
    [Display(Name = "Бележка")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "Вътрешна бележка (не се вижда от заявителя)")]
    public bool IsInternal { get; set; }
}

public class ChangeStatusInputModel
{
    [Required]
    public TicketStatus Status { get; set; }
}

public class DashboardViewModel
{
    public DashboardStats Stats { get; set; } = null!;

    public DateTime NowUtc { get; set; }

    public string UserName { get; set; } = string.Empty;
}

public class HomeViewModel
{
    public PagedResult<TicketListItem>? MyTickets { get; set; }

    public DateTime NowUtc { get; set; }
}

public class ErrorViewModel
{
    public int StatusCode { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string? RequestId { get; set; }
}
