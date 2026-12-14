using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;

namespace TicketHub.Services.Admin;

/// <summary>Приоритет заедно с неговото SLA правило.</summary>
public class PriorityWithSla
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Level { get; set; }

    public string ColorHex { get; set; } = "#6c757d";

    public bool IsActive { get; set; } = true;

    public int FirstResponseMinutes { get; set; }

    public int ResolutionMinutes { get; set; }

    public bool BusinessHoursOnly { get; set; }

    public int TicketCount { get; set; }
}

public interface IPriorityService
{
    Task<IReadOnlyList<PriorityWithSla>> GetAllAsync(CancellationToken ct = default);

    Task<IReadOnlyList<PriorityWithSla>> GetActiveAsync(CancellationToken ct = default);

    Task<PriorityWithSla?> GetAsync(int id, CancellationToken ct = default);

    Task<int> CreateAsync(PriorityWithSla model, CancellationToken ct = default);

    Task UpdateAsync(PriorityWithSla model, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Управление на приоритетите и SLA правилата. Всеки приоритет има точно едно SLA правило,
/// затова двете се редактират заедно. Промяната важи за новите заявки.
/// </summary>
public class PriorityService : IPriorityService
{
    private static readonly Regex HexColor = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);
    private readonly ApplicationDbContext _db;

    public PriorityService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<PriorityWithSla>> GetAllAsync(CancellationToken ct = default) =>
        await Project(_db.Priorities.AsNoTracking()).OrderByDescending(p => p.Level).ToListAsync(ct);

    public async Task<IReadOnlyList<PriorityWithSla>> GetActiveAsync(CancellationToken ct = default) =>
        await Project(_db.Priorities.AsNoTracking().Where(p => p.IsActive && p.SlaPolicy != null))
            .OrderBy(p => p.Level).ToListAsync(ct);

    public Task<PriorityWithSla?> GetAsync(int id, CancellationToken ct = default) =>
        Project(_db.Priorities.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct);

    public async Task<int> CreateAsync(PriorityWithSla model, CancellationToken ct = default)
    {
        Validate(model);
        await EnsureUniqueAsync(model.Name.Trim(), null, ct);

        var priority = new Priority
        {
            Name = model.Name.Trim(),
            Level = model.Level,
            ColorHex = model.ColorHex,
            IsActive = model.IsActive,
            SlaPolicy = new SlaPolicy
            {
                Name = $"SLA – {model.Name.Trim()}",
                FirstResponseMinutes = model.FirstResponseMinutes,
                ResolutionMinutes = model.ResolutionMinutes,
                BusinessHoursOnly = model.BusinessHoursOnly,
                IsActive = true
            }
        };

        _db.Priorities.Add(priority);
        await _db.SaveChangesAsync(ct);
        return priority.Id;
    }

    public async Task UpdateAsync(PriorityWithSla model, CancellationToken ct = default)
    {
        Validate(model);

        var priority = await _db.Priorities.Include(p => p.SlaPolicy).FirstOrDefaultAsync(p => p.Id == model.Id, ct)
            ?? throw new NotFoundException("Приоритетът не е намерен.");

        await EnsureUniqueAsync(model.Name.Trim(), model.Id, ct);

        priority.Name = model.Name.Trim();
        priority.Level = model.Level;
        priority.ColorHex = model.ColorHex;
        priority.IsActive = model.IsActive;

        priority.SlaPolicy ??= new SlaPolicy { PriorityId = priority.Id };
        priority.SlaPolicy.Name = $"SLA – {priority.Name}";
        priority.SlaPolicy.FirstResponseMinutes = model.FirstResponseMinutes;
        priority.SlaPolicy.ResolutionMinutes = model.ResolutionMinutes;
        priority.SlaPolicy.BusinessHoursOnly = model.BusinessHoursOnly;
        priority.SlaPolicy.IsActive = true;

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var priority = await _db.Priorities.FindAsync(new object[] { id }, ct)
            ?? throw new NotFoundException("Приоритетът не е намерен.");

        if (await _db.Tickets.AnyAsync(t => t.PriorityId == id, ct))
        {
            throw new BusinessRuleException("Приоритетът се използва от заявки. Деактивирайте го вместо да го изтривате.");
        }

        _db.Priorities.Remove(priority);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Бизнес правилата за SLA правило.</summary>
    public static void Validate(PriorityWithSla model)
    {
        var name = model.Name?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 40)
        {
            throw new BusinessRuleException("Името трябва да е между 2 и 40 символа.");
        }

        if (model.Level is < 1 or > 10)
        {
            throw new BusinessRuleException("Нивото трябва да е между 1 и 10.");
        }

        if (!HexColor.IsMatch(model.ColorHex ?? string.Empty))
        {
            throw new BusinessRuleException("Цветът трябва да е във формат #RRGGBB.");
        }

        if (model.FirstResponseMinutes < 1)
        {
            throw new BusinessRuleException("Срокът за първа реакция трябва да е поне 1 минута.");
        }

        if (model.ResolutionMinutes < model.FirstResponseMinutes)
        {
            throw new BusinessRuleException("Срокът за решаване не може да е по-кратък от срока за първа реакция.");
        }
    }

    private async Task EnsureUniqueAsync(string name, int? exceptId, CancellationToken ct)
    {
        if (await _db.Priorities.AnyAsync(p => p.Name == name && p.Id != exceptId, ct))
        {
            throw new BusinessRuleException($"Вече има приоритет с име „{name}“.");
        }
    }

    private static IQueryable<PriorityWithSla> Project(IQueryable<Priority> query) =>
        query.Select(p => new PriorityWithSla
        {
            Id = p.Id,
            Name = p.Name,
            Level = p.Level,
            ColorHex = p.ColorHex,
            IsActive = p.IsActive,
            FirstResponseMinutes = p.SlaPolicy != null ? p.SlaPolicy.FirstResponseMinutes : 0,
            ResolutionMinutes = p.SlaPolicy != null ? p.SlaPolicy.ResolutionMinutes : 0,
            BusinessHoursOnly = p.SlaPolicy != null && p.SlaPolicy.BusinessHoursOnly,
            TicketCount = p.Tickets.Count
        });
}
