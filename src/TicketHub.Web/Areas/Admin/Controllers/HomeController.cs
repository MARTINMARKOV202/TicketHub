using Microsoft.AspNetCore.Mvc;

namespace TicketHub.Web.Areas.Admin.Controllers;

/// <summary>Начална страница на администраторската област.</summary>
public class HomeController : AdminControllerBase
{
    public IActionResult Index() => View();
}