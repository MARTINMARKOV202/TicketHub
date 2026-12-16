using Microsoft.AspNetCore.Mvc;
using TicketHub.Services.Admin;
using TicketHub.Services.Common;
using TicketHub.Web.Areas.Admin.Models;

namespace TicketHub.Web.Areas.Admin.Controllers;

/// <summary>Управление на приоритетите и техните SLA правила.</summary>
public class PrioritiesController : AdminControllerBase
{
    private readonly IPriorityService _priorities;

    public PrioritiesController(IPriorityService priorities)
    {
        _priorities = priorities;
    }

    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await _priorities.GetAllAsync(ct));

    [HttpGet]
    public IActionResult Create() => View("Form", new PriorityFormModel());

    [HttpPost]
    public async Task<IActionResult> Create(PriorityFormModel model, CancellationToken ct)
    {
        ValidateSla(model);
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        try
        {
            await _priorities.CreateAsync(model.ToDto(), ct);
            TempData["Success"] = $"Приоритетът „{model.Name}“ и неговото SLA правило са създадени.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var priority = await _priorities.GetAsync(id, ct);
        return priority is null ? NotFound() : View("Form", PriorityFormModel.From(priority));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, PriorityFormModel model, CancellationToken ct)
    {
        model.Id = id;
        ValidateSla(model);
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        try
        {
            await _priorities.UpdateAsync(model.ToDto(), ct);
            TempData["Success"] = "SLA правилото е обновено. Промяната важи за новите заявки.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Form", model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        try
        {
            await _priorities.DeleteAsync(id, ct);
            TempData["Success"] = "Приоритетът е изтрит.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private void ValidateSla(PriorityFormModel model)
    {
        if (model.ResolutionMinutes < model.FirstResponseMinutes)
        {
            ModelState.AddModelError(nameof(model.ResolutionMinutes),
                "Срокът за решаване не може да е по-кратък от срока за първа реакция.");
        }
    }
}
