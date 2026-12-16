using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Options;
using TicketHub.Data;
using TicketHub.Services.Admin;
using TicketHub.Services.Attachments;
using TicketHub.Services.Common;
using TicketHub.Services.Tickets;
using TicketHub.Web.Infrastructure;
using TicketHub.Web.Models;

namespace TicketHub.Web.Controllers;

/// <summary>
/// Заявки: списък, подаване, детайли, бележки, статуси, разпределяне и файлове.
/// Достъпът до конкретна заявка се проверява в бизнес слоя (TicketService).
/// </summary>
[Authorize]
public class TicketsController : Controller
{
    private const string FilterSessionKey = "TicketFilter";

    private readonly ITicketService _tickets;
    private readonly IAttachmentService _attachments;
    private readonly ICategoryService _categories;
    private readonly IPriorityService _priorities;
    private readonly TimeProvider _clock;
    private readonly AttachmentOptions _attachmentOptions;

    public TicketsController(
        ITicketService tickets,
        IAttachmentService attachments,
        ICategoryService categories,
        IPriorityService priorities,
        TimeProvider clock,
        IOptions<AttachmentOptions> attachmentOptions)
    {
        _tickets = tickets;
        _attachments = attachments;
        _categories = categories;
        _priorities = priorities;
        _clock = clock;
        _attachmentOptions = attachmentOptions.Value;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] TicketQuery query, bool reset = false, CancellationToken ct = default)
    {
        // Последният използван филтър се пази в сесията на потребителя.
        if (reset)
        {
            HttpContext.Session.Remove(FilterSessionKey);
            return RedirectToAction(nameof(Index));
        }

        if (Request.Query.Count == 0 && HttpContext.Session.GetString(FilterSessionKey) is { } saved)
        {
            return Redirect(Url.Action(nameof(Index)) + saved);
        }

        if (Request.Query.Count > 0)
        {
            HttpContext.Session.SetString(FilterSessionKey, Request.QueryString.Value ?? string.Empty);
        }

        var actor = User.ToActor();
        var model = new TicketIndexViewModel
        {
            Query = query,
            Result = await _tickets.SearchAsync(query, actor, ct),
            Categories = (await _categories.GetAllAsync(ct)).Select(c => new SelectListItem(c.Name, c.Id.ToString())),
            Priorities = (await _priorities.GetAllAsync(ct)).Select(p => new SelectListItem(p.Name, p.Id.ToString())),
            IsStaff = actor.IsStaff,
            NowUtc = _clock.GetUtcNow().UtcDateTime
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var model = new TicketCreateViewModel();
        await FillCreateListsAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<IActionResult> Create(TicketCreateViewModel model, CancellationToken ct)
    {
        ValidateFiles(model.Files, nameof(model.Files));

        if (!ModelState.IsValid)
        {
            await FillCreateListsAsync(model, ct);
            return View(model);
        }

        var actor = User.ToActor();
        try
        {
            var id = await _tickets.CreateAsync(new CreateTicketRequest
            {
                Title = model.Title,
                Description = model.Description,
                CategoryId = model.CategoryId!.Value,
                PriorityId = model.PriorityId!.Value
            }, actor, ct);

            if (model.Files.Count > 0)
            {
                await _attachments.AddAsync(id, ToUploads(model.Files), actor, ct);
            }

            TempData["Success"] = $"Заявка #{id} е подадена успешно.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await FillCreateListsAsync(model, ct);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var actor = User.ToActor();
        var ticket = await _tickets.GetDetailsAsync(id, actor, ct);
        return View(await BuildDetailsAsync(ticket, actor, ct));
    }

    [HttpPost]
    public async Task<IActionResult> AddComment(int id, [Bind(Prefix = "NewComment")] CommentInputModel input, CancellationToken ct)
    {
        var actor = User.ToActor();
        if (!ModelState.IsValid)
        {
            var ticket = await _tickets.GetDetailsAsync(id, actor, ct);
            var model = await BuildDetailsAsync(ticket, actor, ct);
            model.NewComment = input;
            return View(nameof(Details), model);
        }

        return await RunAsync(id, () => _tickets.AddCommentAsync(id, input.Body, input.IsInternal && actor.IsStaff, actor, ct),
            input.IsInternal ? "Вътрешната бележка е добавена." : "Бележката е добавена.");
    }

    [HttpPost]
    public Task<IActionResult> ChangeStatus(int id, ChangeStatusInputModel input, CancellationToken ct) =>
        RunAsync(id, () => _tickets.ChangeStatusAsync(id, input.Status, User.ToActor(), ct),
            $"Статусът е променен на „{DisplayNames.Status(input.Status)}“.");

    [HttpPost]
    [Authorize(Roles = Roles.Staff)]
    public Task<IActionResult> Assign(int id, string? assigneeId, CancellationToken ct) =>
        RunAsync(id, () => _tickets.AssignAsync(id, string.IsNullOrEmpty(assigneeId) ? null : assigneeId, User.ToActor(), ct),
            "Заявката е разпределена.");

    [HttpPost]
    [Authorize(Roles = Roles.Staff)]
    public Task<IActionResult> TakeOwnership(int id, CancellationToken ct)
    {
        var actor = User.ToActor();
        return RunAsync(id, () => _tickets.AssignAsync(id, actor.UserId, actor, ct), "Поехте заявката.");
    }

    [HttpPost]
    [Authorize(Roles = Roles.Staff)]
    public Task<IActionResult> ChangePriority(int id, int priorityId, CancellationToken ct) =>
        RunAsync(id, () => _tickets.ChangePriorityAsync(id, priorityId, User.ToActor(), ct),
            "Приоритетът е променен и SLA сроковете са преизчислени.");

    [HttpPost]
    [RequestSizeLimit(30 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, List<IFormFile> files, CancellationToken ct)
    {
        if (files.Count == 0)
        {
            TempData["Error"] = "Изберете поне един файл.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return await RunAsync(id, () => _attachments.AddAsync(id, ToUploads(files), User.ToActor(), ct), "Файловете са прикачени.");
    }

    [HttpGet]
    public async Task<IActionResult> Download(int attachmentId, CancellationToken ct)
    {
        var file = await _attachments.DownloadAsync(attachmentId, User.ToActor(), ct);
        // Файлът винаги се изтегля (Content-Disposition: attachment), никога не се изпълнява в браузъра.
        return File(file.Content, file.ContentType, file.FileName);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<IActionResult> RunAsync(int id, Func<Task> action, string successMessage)
    {
        try
        {
            await action();
            TempData["Success"] = successMessage;
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<TicketDetailsViewModel> BuildDetailsAsync(TicketDetails ticket, Actor actor, CancellationToken ct)
    {
        var model = new TicketDetailsViewModel
        {
            Ticket = ticket,
            IsStaff = actor.IsStaff,
            CurrentUserId = actor.UserId,
            NowUtc = _clock.GetUtcNow().UtcDateTime,
            AllowedExtensions = string.Join(", ", _attachmentOptions.AllowedExtensions)
        };

        if (actor.IsStaff)
        {
            model.Assignees = (await _tickets.GetAssignableUsersAsync(ct))
                .Select(u => new SelectListItem(u.FullName, u.Id, u.Id == ticket.AssigneeId));
            model.Priorities = (await _priorities.GetActiveAsync(ct))
                .Select(p => new SelectListItem(p.Name, p.Id.ToString(), p.Id == ticket.PriorityId));
        }

        return model;
    }

    private async Task FillCreateListsAsync(TicketCreateViewModel model, CancellationToken ct)
    {
        model.Categories = (await _categories.GetActiveAsync(ct)).Select(c => new SelectListItem(c.Name, c.Id.ToString()));
        model.Priorities = (await _priorities.GetActiveAsync(ct)).Select(p => new PriorityOption(
            p.Id,
            p.Name,
            $"първа реакция до {DateDisplay.Duration(p.FirstResponseMinutes)}, решаване до {DateDisplay.Duration(p.ResolutionMinutes)}" +
            (p.BusinessHoursOnly ? " (работно време)" : " (24/7)")));
        model.AllowedExtensions = string.Join(", ", _attachmentOptions.AllowedExtensions);
        model.MaxFileSizeMb = _attachmentOptions.MaxFileSizeBytes / 1024 / 1024;
    }

    private void ValidateFiles(IReadOnlyList<IFormFile> files, string key)
    {
        if (files.Count > _attachmentOptions.MaxFilesPerUpload)
        {
            ModelState.AddModelError(key, $"Може да прикачите най-много {_attachmentOptions.MaxFilesPerUpload} файла.");
        }

        foreach (var upload in ToUploads(files))
        {
            var error = AttachmentRules.Validate(upload, _attachmentOptions);
            if (error is not null)
            {
                ModelState.AddModelError(key, error);
            }
        }
    }

    private static List<UploadedFile> ToUploads(IEnumerable<IFormFile> files) =>
        files.Select(f => new UploadedFile(f.FileName, f.ContentType, f.Length, f.OpenReadStream)).ToList();
}
