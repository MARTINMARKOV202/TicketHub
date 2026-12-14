using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;

namespace TicketHub.Services.Admin;

public record CategoryDto(int Id, string Name, string? Description, bool IsActive, int TicketCount);

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default);

    Task<IReadOnlyList<CategoryDto>> GetActiveAsync(CancellationToken ct = default);

    Task<CategoryDto?> GetAsync(int id, CancellationToken ct = default);

    Task<int> CreateAsync(string name, string? description, CancellationToken ct = default);

    Task UpdateAsync(int id, string name, string? description, bool isActive, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);
}

/// <summary>Управление на категориите (администраторска част).</summary>
public class CategoryService : ICategoryService
{
    private readonly ApplicationDbContext _db;

    public CategoryService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default) =>
        await _db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive, c.Tickets.Count))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CategoryDto>> GetActiveAsync(CancellationToken ct = default) =>
        await _db.Categories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive, 0))
            .ToListAsync(ct);

    public Task<CategoryDto?> GetAsync(int id, CancellationToken ct = default) =>
        _db.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive, c.Tickets.Count))
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateAsync(string name, string? description, CancellationToken ct = default)
    {
        name = Normalize(name);
        await EnsureUniqueAsync(name, null, ct);

        var category = new Category { Name = name, Description = description?.Trim(), IsActive = true };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);
        return category.Id;
    }

    public async Task UpdateAsync(int id, string name, string? description, bool isActive, CancellationToken ct = default)
    {
        var category = await _db.Categories.FindAsync(new object[] { id }, ct)
            ?? throw new NotFoundException("Категорията не е намерена.");

        name = Normalize(name);
        await EnsureUniqueAsync(name, id, ct);

        category.Name = name;
        category.Description = description?.Trim();
        category.IsActive = isActive;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var category = await _db.Categories.FindAsync(new object[] { id }, ct)
            ?? throw new NotFoundException("Категорията не е намерена.");

        if (await _db.Tickets.AnyAsync(t => t.CategoryId == id, ct))
        {
            throw new BusinessRuleException("Категорията се използва от заявки. Деактивирайте я вместо да я изтривате.");
        }

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync(ct);
    }

    private static string Normalize(string name)
    {
        name = name?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 60)
        {
            throw new BusinessRuleException("Името трябва да е между 2 и 60 символа.");
        }

        return name;
    }

    private async Task EnsureUniqueAsync(string name, int? exceptId, CancellationToken ct)
    {
        var exists = await _db.Categories.AnyAsync(c => c.Name == name && c.Id != exceptId, ct);
        if (exists)
        {
            throw new BusinessRuleException($"Вече има категория с име „{name}“.");
        }
    }
}
