using Microsoft.AspNetCore.Mvc;
using TicketHub.Services.Admin;
using TicketHub.Services.Common;
using TicketHub.Web.Areas.Admin.Models;

namespace TicketHub.Web.Areas.Admin.Controllers;

/// <summary>CRUD за категориите на заявките.</summary>
public class CategoriesController : AdminControllerBase
{
    private readonly ICategoryService _categories;

    public CategoriesController(ICategoryService categories)
    {
        _categories = categories;
    }

    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await _categories.GetAllAsync(ct));

    [HttpGet]
    public IActionResult Create() => View("Form", new CategoryFormModel());

    [HttpPost]
    public async Task<IActionResult> Create(CategoryFormModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        try
        {
            await _categories.CreateAsync(model.Name, model.Description, ct);
            TempData["Success"] = $"Категорията „{model.Name}“ е създадена.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(nameof(model.Name), ex.Message);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var category = await _categories.GetAsync(id, ct);
        if (category is null)
        {
            return NotFound();
        }

        return View("Form", new CategoryFormModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            IsActive = category.IsActive
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, CategoryFormModel model, CancellationToken ct)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        try
        {
            await _categories.UpdateAsync(id, model.Name, model.Description, model.IsActive, ct);
            TempData["Success"] = "Промените са записани.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(nameof(model.Name), ex.Message);
            return View("Form", model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        try
        {
            await _categories.DeleteAsync(id, ct);
            TempData["Success"] = "Категорията е изтрита.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}
