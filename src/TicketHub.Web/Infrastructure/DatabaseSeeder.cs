using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services.Sla;

namespace TicketHub.Web.Infrastructure;

/// <summary>
/// Начални данни (seeding): роли, демонстрационни акаунти, категории,
/// приоритети със SLA правила, статии в базата знания и примерни заявки.
/// Изпълнява се само върху празна база.
/// </summary>
public class DatabaseSeeder
{
    public const string AdminEmail = "admin@tickethub.bg";
    public const string AgentEmail = "agent@tickethub.bg";
    public const string Agent2Email = "agent2@tickethub.bg";
    public const string RequesterEmail = "user@tickethub.bg";
    public const string Requester2Email = "user2@tickethub.bg";

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly RoleManager<IdentityRole> _roles;
    private readonly ISlaService _sla;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _clock;

    public DatabaseSeeder(
        ApplicationDbContext db,
        UserManager<ApplicationUser> users,
        RoleManager<IdentityRole> roles,
        ISlaService sla,
        IConfiguration configuration,
        TimeProvider clock)
    {
        _db = db;
        _users = users;
        _roles = roles;
        _sla = sla;
        _configuration = configuration;
        _clock = clock;
    }

    public async Task SeedAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await _roles.RoleExistsAsync(role))
            {
                await _roles.CreateAsync(new IdentityRole(role));
            }
        }

        if (!await _db.Categories.AnyAsync())
        {
            _db.Categories.AddRange(
                new Category { Name = "Хардуер", Description = "Компютри, монитори, периферия" },
                new Category { Name = "Софтуер", Description = "Инсталиране и грешки в програми" },
                new Category { Name = "Мрежа и интернет", Description = "Wi-Fi, VPN, достъп до интернет" },
                new Category { Name = "Акаунти и достъп", Description = "Пароли, права, нови акаунти" },
                new Category { Name = "Принтери", Description = "Печат, сканиране, консумативи" },
                new Category { Name = "Друго", Description = "Всичко останало" });
        }

        if (!await _db.Priorities.AnyAsync())
        {
            _db.Priorities.AddRange(
                NewPriority("Нисък", 1, "#6c757d", firstResponse: 8 * 60, resolution: 5 * 9 * 60, businessHours: true),
                NewPriority("Среден", 2, "#0d6efd", firstResponse: 4 * 60, resolution: 2 * 9 * 60, businessHours: true),
                NewPriority("Висок", 3, "#fd7e14", firstResponse: 60, resolution: 9 * 60, businessHours: true),
                NewPriority("Критичен", 4, "#dc3545", firstResponse: 30, resolution: 4 * 60, businessHours: false));
        }

        await _db.SaveChangesAsync();

        if (!_configuration.GetValue("Seed:DemoData", true) || await _db.Users.AnyAsync())
        {
            return;
        }

        var password = _configuration["Seed:DemoPassword"] ?? "Demo123!";
        var admin = await CreateUserAsync(AdminEmail, "Мария Георгиева", "ИТ отдел", Roles.Admin, password);
        var agent = await CreateUserAsync(AgentEmail, "Петър Иванов", "Техническа поддръжка", Roles.Agent, password);
        var agent2 = await CreateUserAsync(Agent2Email, "Елена Димитрова", "Техническа поддръжка", Roles.Agent, password);
        var user = await CreateUserAsync(RequesterEmail, "Иван Петров", "Счетоводство", Roles.Requester, password);
        var user2 = await CreateUserAsync(Requester2Email, "Гергана Стоянова", "Маркетинг", Roles.Requester, password);

        await SeedTicketsAsync(agent, agent2, user, user2);
    }

    private static Priority NewPriority(string name, int level, string color, int firstResponse, int resolution, bool businessHours) =>
        new()
        {
            Name = name,
            Level = level,
            ColorHex = color,
            SlaPolicy = new SlaPolicy
            {
                Name = $"SLA – {name}",
                FirstResponseMinutes = firstResponse,
                ResolutionMinutes = resolution,
                BusinessHoursOnly = businessHours
            }
        };

    private async Task<ApplicationUser> CreateUserAsync(string email, string name, string department, string role, string password)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = name,
            Department = department,
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };

        var result = await _users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Неуспешно създаване на демо потребител: " +
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }

        await _users.AddToRoleAsync(user, role);
        return user;
    }

    private async Task SeedTicketsAsync(ApplicationUser agent, ApplicationUser agent2, ApplicationUser user, ApplicationUser user2)
    {
        var categories = await _db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);
        var priorities = await _db.Priorities.Include(p => p.SlaPolicy).ToDictionaryAsync(p => p.Name);
        var now = _clock.GetUtcNow().UtcDateTime;

        Ticket NewTicket(string title, string description, string category, string priority, ApplicationUser requester,
            ApplicationUser? assignee, TicketStatus status, double hoursAgo)
        {
            var created = now.AddHours(-hoursAgo);
            var p = priorities[priority];
            var ticket = new Ticket
            {
                Title = title,
                Description = description,
                CategoryId = categories[category],
                PriorityId = p.Id,
                RequesterId = requester.Id,
                AssigneeId = assignee?.Id,
                Status = status,
                CreatedAt = created,
                UpdatedAt = created
            };
            _sla.ApplyPolicy(ticket, p.SlaPolicy!, created);
            ticket.History.Add(new TicketHistory { Action = TicketHistoryAction.Created, UserId = requester.Id, CreatedAt = created });
            if (assignee is not null)
            {
                ticket.History.Add(new TicketHistory { Action = TicketHistoryAction.Assigned, NewValue = assignee.FullName, CreatedAt = created });
            }

            return ticket;
        }

        void Respond(Ticket t, ApplicationUser agentUser, string text, double hoursAfterCreate)
        {
            var at = t.CreatedAt.AddHours(hoursAfterCreate);
            t.Comments.Add(new TicketComment { AuthorId = agentUser.Id, Body = text, CreatedAt = at });
            t.FirstRespondedAt ??= at;
            t.FirstResponseBreached = t.FirstRespondedAt > t.FirstResponseDueAt;
            t.History.Add(new TicketHistory { Action = TicketHistoryAction.FirstResponse, UserId = agentUser.Id, CreatedAt = at });
            t.UpdatedAt = at;
        }

        void Resolve(Ticket t, double hoursAfterCreate)
        {
            t.ResolvedAt = t.CreatedAt.AddHours(hoursAfterCreate);
            t.ResolutionBreached = t.ResolvedAt > t.ResolutionDueAt;
            t.UpdatedAt = t.ResolvedAt.Value;
        }

        var t1 = NewTicket("Не мога да вляза в имейла си", "От сутринта Outlook ми показва грешка „Невалидна парола“, въпреки че не съм я сменял.",
            "Акаунти и достъп", "Висок", user, agent, TicketStatus.InProgress, 3);
        Respond(t1, agent, "Здравейте! Проверявам акаунта ви. Моля, не опитвайте повече да влизате, за да не се заключи.", 0.5);
        t1.Comments.Add(new TicketComment { AuthorId = agent.Id, Body = "Акаунтът е заключен след 5 грешни опита от телефона. Ще го отключа след проверка.", IsInternal = true, CreatedAt = t1.CreatedAt.AddHours(0.7) });
        t1.History.Add(new TicketHistory { Action = TicketHistoryAction.InternalNoteAdded, UserId = agent.Id, CreatedAt = t1.CreatedAt.AddHours(0.7) });

        var t2 = NewTicket("Принтерът на 2-ри етаж не печата", "Принтерът HP LaserJet в стая 204 показва „Paper jam“, но вътре няма хартия.",
            "Принтери", "Среден", user2, agent2, TicketStatus.Open, 6);

        var t3 = NewTicket("Сървърът за фактури не отговаря", "Системата за фактуриране дава грешка 503 за всички в отдела. Не можем да издаваме фактури.",
            "Софтуер", "Критичен", user, agent, TicketStatus.InProgress, 5);
        Respond(t3, agent, "Проблемът е ескалиран към администратора на сървъра. Ще ви информираме.", 0.8);

        var t4 = NewTicket("Нужен ми е достъп до споделената папка „Маркетинг 2027“", "Започвам работа по новата кампания и ми трябва достъп за четене и писане.",
            "Акаунти и достъп", "Нисък", user2, null, TicketStatus.New, 1);

        var t5 = NewTicket("Бавен интернет в заседателната зала", "По време на онлайн срещи видеото постоянно замръзва.",
            "Мрежа и интернет", "Среден", user, agent2, TicketStatus.WaitingOnRequester, 30);
        Respond(t5, agent2, "Може ли да ни кажете в кои часове се случва най-често и с кой лаптоп?", 2);
        t5.SlaPausedAt = t5.CreatedAt.AddHours(2);
        t5.History.Add(new TicketHistory { Action = TicketHistoryAction.StatusChanged, UserId = agent2.Id, OldValue = "В процес", NewValue = "Чака заявителя", CreatedAt = t5.SlaPausedAt.Value });

        var t6 = NewTicket("Монитор не се включва", "Вторият монитор на бюрото ми не показва картина след преместването.",
            "Хардуер", "Нисък", user2, agent, TicketStatus.Resolved, 72);
        Respond(t6, agent, "Сменихме HDMI кабела – мониторът работи. Моля, потвърдете.", 4);
        Resolve(t6, 5);

        var t7 = NewTicket("Инсталиране на Adobe Reader", "Моля, инсталирайте Adobe Reader на новия ми лаптоп.",
            "Софтуер", "Нисък", user, agent2, TicketStatus.Closed, 200);
        Respond(t7, agent2, "Инсталирано е.", 3);
        Resolve(t7, 3);
        t7.ClosedAt = t7.ResolvedAt!.Value.AddHours(20);

        var t8 = NewTicket("VPN връзката прекъсва", "VPN-ът прекъсва на всеки 10–15 минути, когато работя от вкъщи.",
            "Мрежа и интернет", "Висок", user2, agent, TicketStatus.Resolved, 120);
        Respond(t8, agent, "Обновихме VPN клиента до последната версия.", 3);
        Resolve(t8, 30);

        var t9 = NewTicket("Клавиатурата има залепнали клавиши", "Клавишите „Е“ и „Н“ не работят добре.",
            "Хардуер", "Нисък", user, agent2, TicketStatus.Closed, 400);
        Respond(t9, agent2, "Ще ви донесем нова клавиатура днес.", 1);
        Resolve(t9, 6);
        t9.ClosedAt = t9.ResolvedAt!.Value.AddHours(2);

        _db.Tickets.AddRange(t1, t2, t3, t4, t5, t6, t7, t8, t9);
        await _db.SaveChangesAsync();
    }
}

public static class DatabaseInitializer
{
    /// <summary>
    /// Прилага миграциите (SQL Server) или създава схемата (тестова база) и пуска seed-а.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (db.Database.IsSqlServer())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();
    }
}
