using System.ComponentModel.DataAnnotations;

namespace TicketHub.Web.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Въведете имейл.")]
    [EmailAddress(ErrorMessage = "Въведете валиден имейл адрес.")]
    [Display(Name = "Имейл")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете парола.")]
    [DataType(DataType.Password)]
    [Display(Name = "Парола")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Запомни ме")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Въведете име и фамилия.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Името трябва да е между {2} и {1} символа.")]
    [Display(Name = "Име и фамилия")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете имейл.")]
    [EmailAddress(ErrorMessage = "Въведете валиден имейл адрес.")]
    [StringLength(100, ErrorMessage = "Имейлът е твърде дълъг.")]
    [Display(Name = "Имейл")]
    public string Email { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Отделът е твърде дълъг.")]
    [Display(Name = "Отдел")]
    public string? Department { get; set; }

    [Required(ErrorMessage = "Въведете парола.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Паролата трябва да е поне {2} символа.")]
    [RegularExpression(@"^(?=.*[a-zа-я])(?=.*[A-ZА-Я])(?=.*\d).+$",
        ErrorMessage = "Паролата трябва да съдържа малка буква, главна буква и цифра.")]
    [DataType(DataType.Password)]
    [Display(Name = "Парола")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Повторете паролата.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Паролите не съвпадат.")]
    [Display(Name = "Повторете паролата")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfileViewModel
{
    public string Email { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете име и фамилия.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Името трябва да е между {2} и {1} символа.")]
    [Display(Name = "Име и фамилия")]
    public string FullName { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Отделът е твърде дълъг.")]
    [Display(Name = "Отдел")]
    public string? Department { get; set; }

    [Phone(ErrorMessage = "Въведете валиден телефонен номер.")]
    [Display(Name = "Телефон")]
    public string? PhoneNumber { get; set; }

    public int TicketCount { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Въведете текущата парола.")]
    [DataType(DataType.Password)]
    [Display(Name = "Текуща парола")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете нова парола.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Паролата трябва да е поне {2} символа.")]
    [RegularExpression(@"^(?=.*[a-zа-я])(?=.*[A-ZА-Я])(?=.*\d).+$",
        ErrorMessage = "Паролата трябва да съдържа малка буква, главна буква и цифра.")]
    [DataType(DataType.Password)]
    [Display(Name = "Нова парола")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Повторете новата парола.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Паролите не съвпадат.")]
    [Display(Name = "Повторете новата парола")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
