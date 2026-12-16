using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketHub.Data;

namespace TicketHub.Web.Areas.Admin.Controllers;

/// <summary>
/// Базов клас за администраторската област: всички наследници са в Area "Admin"
/// и изискват роля Admin.
/// </summary>
[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public abstract class AdminControllerBase : Controller
{
}
