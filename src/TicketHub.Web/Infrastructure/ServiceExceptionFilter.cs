using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TicketHub.Services.Common;

namespace TicketHub.Web.Infrastructure;

/// <summary>
/// Превръща изключенията от бизнес слоя в подходящ HTTP отговор:
/// NotFound -> 404, Forbidden -> 403. BusinessRuleException се обработва в самите контролери,
/// за да може съобщението да се покаже във формата.
/// </summary>
public class ServiceExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        switch (context.Exception)
        {
            case NotFoundException:
                context.Result = new NotFoundResult();
                context.ExceptionHandled = true;
                break;
            case ForbiddenException:
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                context.ExceptionHandled = true;
                break;
        }
    }
}
