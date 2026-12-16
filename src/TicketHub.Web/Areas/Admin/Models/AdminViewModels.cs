using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using TicketHub.Services.Admin;

namespace TicketHub.Web.Areas.Admin.Models;

public class CategoryFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Въведете име.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "Името трябва да е между {2} и {1} символа.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Описанието е до {1} символа.")]
    [Display(Name = "Описание")]
    public string? Description { get; set; }

    [Display(Name = "Активна")]
    public bool IsActive { get; set; } = true;
}

public class PriorityFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Въведете име.")]
    [StringLength(40, MinimumLength = 2, ErrorMessage = "Името трябва да е между {2} и {1} символа.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [Range(1, 10, ErrorMessage = "Нивото трябва да е между {1} и {2}.")]
    [Display(Name = "Ниво (1 = най-нисък)")]
    public int Level { get; set; } = 1;

    [Required(ErrorMessage = "Изберете цвят.")]
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Цветът трябва да е във формат #RRGGBB.")]
    [Display(Name = "Цвят")]
    public string ColorHex { get; set; } = "#0d6efd";

    [Display(Name = "Активен")]
    public bool IsActive { get; set; } = true;

    [Range(1, 100000, ErrorMessage = "Срокът трябва да е между {1} и {2} минути.")]
    [Display(Name = "Първа реакция (минути)")]
    public int FirstResponseMinutes { get; set; } = 60;

    [Range(1, 100000, ErrorMessage = "Срокът трябва да е между {1} и {2} минути.")]
    [Display(Name = "Решаване (минути)")]
    public int ResolutionMinutes { get; set; } = 480;

    [Display(Name = "Само в работно време (пон–пет, 09:00–18:00)")]
    public bool BusinessHoursOnly { get; set; } = true;

    public PriorityWithSla ToDto() => new()
    {
        Id = Id,
        Name = Name,
        Level = Level,
        ColorHex = ColorHex,
        IsActive = IsActive,
        FirstResponseMinutes = FirstResponseMinutes,
        ResolutionMinutes = ResolutionMinutes,
        BusinessHoursOnly = BusinessHoursOnly
    };

    public static PriorityFormModel From(PriorityWithSla p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Level = p.Level,
        ColorHex = p.ColorHex,
        IsActive = p.IsActive,
        FirstResponseMinutes = p.FirstResponseMinutes,
        ResolutionMinutes = p.ResolutionMinutes,
        BusinessHoursOnly = p.BusinessHoursOnly
    };
}
