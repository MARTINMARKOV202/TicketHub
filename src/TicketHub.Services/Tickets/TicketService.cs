using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;
using TicketHub.Services.Notifications;
using TicketHub.Services.Sla;

namespace TicketHub.Services.Tickets;

/// <summary>
/// Основната бизнес логика за заявките: създаване, видимост, бележки,
/// промяна на статус, разпределяне и повторно отваряне.
/// </summary>
public interface ITicketService
{
    Task<int> CreateAsync(CreateTicketRequest request, Actor actor, CancellationToken ct = default);

    Task<PagedResult<TicketListItem>> SearchAsync(TicketQuery query, Actor actor, CancellationToken ct = default);

    Task<TicketDetails> GetDetailsAsync(int ticketId, Actor actor, CancellationToken ct = default);

    Task AddCommentAsync(int ticketId, string body, bool isInternal, Actor actor, CancellationToken ct = default);

    Task ChangeStatusAsync(int ticketId, TicketStatus newStatus, Actor actor, CancellationToken ct = default);

    Task AssignAsync(int ticketId, string? assigneeId, Actor actor, CancellationToken ct = default);

    Task ChangePriorityAsync(int ticketId, int priorityId, Actor actor, CancellationToken ct = default);

    Task<IReadOnlyList<UserOption>> GetAssignableUsersAsync(CancellationToken ct = default);

    Task<DashboardStats> GetDashboardAsync(Actor actor, CancellationToken ct = default);

    /// <summary>Проверява дали потребителят може да вижда заявката (за изтегляне на файлове и др.).</summary>
    Task<bool> CanViewAsync(int ticketId, Actor actor, CancellationToken ct = default);
}

public class TicketService : ITicketService
{
    private readonly ApplicationDbContext _db;
    private readonly ISlaService _sla;
    private readonly IAssignmentStrategy _assignment;
    private readonly INotificationService _notifications;
    private readonly TimeProvider _clock;
    private readonly TicketOptions _options;

    public TicketService(
        ApplicationDbContext db,
        ISlaService sla,
        IAssignmentStrategy assignment,
        INotificationService notifications,
        TimeProvider clock,
        IOptions<TicketOptions> options)
    {
        _db = db;
        _sla = sla;
        _assignment = assignment;
        _notifications = notifications;
        _clock = clock;
        _options = options.Value;
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    // ------------------------------------------------------------------ Create

    public async Task<int> CreateAsync(CreateTicketRequest request, Actor actor, CancellationToken ct = default)
    {
        var title = request.Title?.Trim() ?? string.Empty;
        var description = request.Description?.Trim() ?? string.Empty;

        if (title.Length < 5 || title.Length > 150)
        {
            throw new BusinessRuleException("Заглавието трябва да е между 5 и 150 символа.");
        }

        if (description.Length < 10 || description.Length > 4000)
        {
            throw new BusinessRuleException("Описанието трябва да е между 10 и 4000 символа.");
        }

        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == request.CategoryId && c.IsActive, ct)
            ?? throw new BusinessRuleException("Изберете валидна категория.");

        var priority = await _db.Priorities
            .Include(p => p.SlaPolicy)
            .FirstOrDefaultAsync(p => p.Id == request.PriorityId && p.IsActive, ct)
            ?? throw new BusinessRuleException("Изберете валиден приоритет.");

        var policy = priority.SlaPolicy
            ?? throw new BusinessRuleException("За избрания приоритет няма SLA правило. Свържете се с администратор.");

        var now = Now;
        var ticket = new Ticket
        {
            Title = title,
            Description = description,
            CategoryId = category.Id,
            PriorityId = priority.Id,
            RequesterId = actor.UserId,
            Status = TicketStatus.New,
            CreatedAt = now,
            UpdatedAt = now
        };

        _sla.ApplyPolicy(ticket, policy, now);
        ticket.History.Add(new TicketHistory { Action = TicketHistoryAction.Created, UserId = actor.UserId, CreatedAt = now });

        if (_options.AutoAssign)
        {
            var assigneeId = await _assignment.PickAssigneeAsync(ct);
            if (assigneeId is not null)
            {
                ticket.AssigneeId = assigneeId;
                ticket.Status = TicketStatus.Open;
                ticket.History.Add(new TicketHistory
                {
                    Action = TicketHistoryAction.Assigned,
                    NewValue = await UserNameAsync(assigneeId, ct),
                    CreatedAt = now
                });
            }
        }

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(ct);

        if (ticket.AssigneeId is not null)
        {
            _notifications.Queue(ticket.AssigneeId, NotificationType.TicketAssigned,
                $"Нова заявка #{ticket.Id} е разпределена към вас: {ticket.Title}", ticket.Id);
        }
        else
        {
            await NotifyAdminsAsync($"Нова неразпределена заявка #{ticket.Id}: {ticket.Title}", ticket.Id, NotificationType.Info, ct);
        }

        await _db.SaveChangesAsync(ct);
        return ticket.Id;
    }

    // ------------------------------------------------------------------ Read

    public async Task<PagedResult<TicketListItem>> SearchAsync(TicketQuery query, Actor actor, CancellationToken ct = default)
    {
        var now = Now;
        IQueryable<Ticket> tickets = _db.Tickets.AsNoTracking();

        // Видимост: заявителят вижда само своите заявки.
        if (!actor.IsStaff)
        {
            tickets = tickets.Where(t => t.RequesterId == actor.UserId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var idTerm = term.TrimStart('#');
            if (int.TryParse(idTerm, out var id))
            {
                tickets = tickets.Where(t => t.Id == id || t.Title.Contains(term));
            }
            else
            {
                // EF Core генерира параметризирана заявка (LIKE @p) – защита от SQL Injection.
                tickets = tickets.Where(t => t.Title.Contains(term) || t.Description.Contains(term));
            }
        }

        if (query.Status is { } status)
        {
            tickets = tickets.Where(t => t.Status == status);
        }

        if (query.ActiveOnly)
        {
            var active = TicketWorkflow.ActiveStatuses;
            tickets = tickets.Where(t => active.Contains(t.Status));
        }

        if (query.CategoryId is { } categoryId)
        {
            tickets = tickets.Where(t => t.CategoryId == categoryId);
        }

        if (query.PriorityId is { } priorityId)
        {
            tickets = tickets.Where(t => t.PriorityId == priorityId);
        }

        if (actor.IsStaff)
        {
            if (query.Scope == "mine")
            {
                tickets = tickets.Where(t => t.AssigneeId == actor.UserId);
            }
            else if (query.Scope == "unassigned")
            {
                tickets = tickets.Where(t => t.AssigneeId == null);
            }
        }

        if (query.SlaRiskOnly)
        {
            var active = TicketWorkflow.ActiveStatuses;
            var horizon = now.AddHours(2);
            tickets = tickets.Where(t => active.Contains(t.Status) && t.SlaPausedAt == null &&
                (t.ResolutionDueAt <= horizon || (t.FirstRespondedAt == null && t.FirstResponseDueAt <= horizon)));
        }

        tickets = query.Sort switch
        {
            "newest" => tickets.OrderByDescending(t => t.CreatedAt),
            "oldest" => tickets.OrderBy(t => t.CreatedAt),
            "priority" => tickets.OrderByDescending(t => t.Priority.Level).ThenBy(t => t.ResolutionDueAt),
            "updated" => tickets.OrderByDescending(t => t.UpdatedAt),
            _ => tickets.OrderBy(t => t.Status == TicketStatus.Resolved || t.Status == TicketStatus.Closed)
                        .ThenBy(t => t.ResolutionDueAt)
        };

        var total = await tickets.CountAsync(ct);
        var pageSize = Math.Max(1, _options.PageSize);
        var page = Math.Clamp(query.Page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));

        var rows = await tickets
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(t => t.Category)
            .Include(t => t.Priority)
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .ToListAsync(ct);

        return new PagedResult<TicketListItem>(rows.Select(t => ToListItem(t, now)).ToList(), page, pageSize, total);
    }

    public async Task<TicketDetails> GetDetailsAsync(int ticketId, Actor actor, CancellationToken ct = default)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Category)
            .Include(t => t.Priority)
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .Include(t => t.Comments).ThenInclude(c => c.Author)
            .Include(t => t.Attachments).ThenInclude(a => a.UploadedBy)
            .Include(t => t.History).ThenInclude(h => h.User)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        EnsureVisible(ticket, actor);

        var staffIds = (await UserQueries.StaffUserIds(_db).ToListAsync(ct)).ToHashSet();
        var now = Now;

        // Видимост на бележките: заявителят НЕ вижда вътрешните бележки и свързаната с тях история.
        var comments = ticket!.Comments
            .Where(c => actor.IsStaff || !c.IsInternal)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(c.Id, c.Author.FullName, staffIds.Contains(c.AuthorId), c.Body, c.IsInternal, c.CreatedAt))
            .ToList();

        var history = ticket.History
            .Where(h => actor.IsStaff || h.Action != TicketHistoryAction.InternalNoteAdded)
            .OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)
            .Select(h => new HistoryDto(h.Action, h.User?.FullName, h.OldValue, h.NewValue, h.CreatedAt))
            .ToList();

        var isClosed = ticket.Status == TicketStatus.Closed;

        return new TicketDetails
        {
            Id = ticket.Id,
            Title = ticket.Title,
            Description = ticket.Description,
            Status = ticket.Status,
            CategoryId = ticket.CategoryId,
            CategoryName = ticket.Category.Name,
            PriorityId = ticket.PriorityId,
            PriorityName = ticket.Priority.Name,
            PriorityColor = ticket.Priority.ColorHex,
            RequesterId = ticket.RequesterId,
            RequesterName = ticket.Requester.FullName,
            RequesterEmail = ticket.Requester.Email ?? string.Empty,
            AssigneeId = ticket.AssigneeId,
            AssigneeName = ticket.Assignee?.FullName,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            FirstResponseDueAt = ticket.FirstResponseDueAt,
            ResolutionDueAt = ticket.ResolutionDueAt,
            FirstRespondedAt = ticket.FirstRespondedAt,
            ResolvedAt = ticket.ResolvedAt,
            ClosedAt = ticket.ClosedAt,
            ReopenCount = ticket.ReopenCount,
            FirstResponseState = _sla.EvaluateFirstResponse(ticket, now),
            ResolutionState = _sla.EvaluateResolution(ticket, now),
            Comments = comments,
            Attachments = ticket.Attachments
                .OrderBy(a => a.UploadedAt)
                .Select(a => new AttachmentDto(a.Id, a.FileName, a.SizeBytes, a.UploadedBy.FullName, a.UploadedAt))
                .ToList(),
            History = history,
            AllowedStatuses = AllowedStatusesFor(ticket, actor, now),
            CanComment = !isClosed,
            CanAddInternalNote = actor.IsStaff,
            CanAssign = actor.IsStaff && !isClosed,
            CanChangePriority = actor.IsStaff && TicketWorkflow.IsActive(ticket.Status)
        };
    }

    public async Task<bool> CanViewAsync(int ticketId, Actor actor, CancellationToken ct = default)
    {
        if (actor.IsStaff)
        {
            return await _db.Tickets.AnyAsync(t => t.Id == ticketId, ct);
        }

        return await _db.Tickets.AnyAsync(t => t.Id == ticketId && t.RequesterId == actor.UserId, ct);
    }

    public async Task<IReadOnlyList<UserOption>> GetAssignableUsersAsync(CancellationToken ct = default)
    {
        var staffIds = UserQueries.StaffUserIds(_db);
        return await _db.Users
            .Where(u => staffIds.Contains(u.Id) && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new UserOption(u.Id, u.FullName))
            .ToListAsync(ct);
    }

    public async Task<DashboardStats> GetDashboardAsync(Actor actor, CancellationToken ct = default)
    {
        var now = Now;
        var active = TicketWorkflow.ActiveStatuses;
        var horizon = now.AddHours(2);
        var startOfDay = now.Date;

        var activeTickets = _db.Tickets.AsNoTracking().Where(t => active.Contains(t.Status));

        var open = await activeTickets.CountAsync(ct);
        var unassigned = await activeTickets.CountAsync(t => t.AssigneeId == null, ct);
        var mine = await activeTickets.CountAsync(t => t.AssigneeId == actor.UserId, ct);
        var breached = await activeTickets.CountAsync(t =>
            t.SlaPausedAt == null && (t.ResolutionDueAt < now || (t.FirstRespondedAt == null && t.FirstResponseDueAt < now)), ct);
        var atRisk = await activeTickets.CountAsync(t =>
            t.SlaPausedAt == null &&
            ((t.ResolutionDueAt >= now && t.ResolutionDueAt <= horizon) ||
             (t.FirstRespondedAt == null && t.FirstResponseDueAt >= now && t.FirstResponseDueAt <= horizon)), ct);
        var resolvedToday = await _db.Tickets.CountAsync(t => t.ResolvedAt != null && t.ResolvedAt >= startOfDay, ct);

        var myQueue = await SearchAsync(new TicketQuery { Scope = "mine", ActiveOnly = true }, actor, ct);
        var urgent = await SearchAsync(new TicketQuery { SlaRiskOnly = true }, actor, ct);

        return new DashboardStats(open, unassigned, mine, atRisk, breached, resolvedToday,
            myQueue.Items.Take(8).ToList(), urgent.Items.Take(8).ToList());
    }

    // ------------------------------------------------------------------ Update

    public async Task AddCommentAsync(int ticketId, string body, bool isInternal, Actor actor, CancellationToken ct = default)
    {
        body = body?.Trim() ?? string.Empty;
        if (body.Length is < 2 or > 4000)
        {
            throw new BusinessRuleException("Бележката трябва да е между 2 и 4000 символа.");
        }

        if (isInternal && !actor.IsStaff)
        {
            throw new ForbiddenException("Само служителите могат да добавят вътрешни бележки.");
        }

        var ticket = await LoadForUpdateAsync(ticketId, actor, ct);
        if (ticket.Status == TicketStatus.Closed)
        {
            throw new BusinessRuleException("Заявката е затворена. Отворете я повторно, за да добавите бележка.");
        }

        var now = Now;
        ticket.Comments.Add(new TicketComment
        {
            AuthorId = actor.UserId,
            Body = body,
            IsInternal = isInternal,
            CreatedAt = now
        });
        ticket.History.Add(new TicketHistory
        {
            Action = isInternal ? TicketHistoryAction.InternalNoteAdded : TicketHistoryAction.CommentAdded,
            UserId = actor.UserId,
            CreatedAt = now
        });
        ticket.UpdatedAt = now;

        if (actor.IsStaff && !isInternal)
        {
            RegisterFirstResponse(ticket, actor.UserId, now);
        }

        // Отговор от заявителя, докато заявката чака него -> обратно „В процес“ и SLA продължава.
        if (!actor.IsStaff && ticket.Status == TicketStatus.WaitingOnRequester)
        {
            SetStatus(ticket, TicketStatus.InProgress, actor.UserId, now);
        }

        if (!isInternal)
        {
            if (actor.IsStaff)
            {
                _notifications.Queue(ticket.RequesterId, NotificationType.NewComment,
                    $"Нов отговор по заявка #{ticket.Id}: {ticket.Title}", ticket.Id);
            }
            else if (ticket.AssigneeId is not null)
            {
                _notifications.Queue(ticket.AssigneeId, NotificationType.NewComment,
                    $"Заявителят добави бележка по заявка #{ticket.Id}", ticket.Id);
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ChangeStatusAsync(int ticketId, TicketStatus newStatus, Actor actor, CancellationToken ct = default)
    {
        var ticket = await LoadForUpdateAsync(ticketId, actor, ct);
        var now = Now;

        if (ticket.Status == newStatus)
        {
            return;
        }

        if (!AllowedStatusesFor(ticket, actor, now).Contains(newStatus))
        {
            throw new BusinessRuleException(
                $"Не може да смените статуса от „{DisplayNames.Status(ticket.Status)}“ на „{DisplayNames.Status(newStatus)}“.");
        }

        SetStatus(ticket, newStatus, actor.UserId, now);

        var recipient = actor.UserId == ticket.RequesterId ? ticket.AssigneeId : ticket.RequesterId;
        if (recipient is not null)
        {
            _notifications.Queue(recipient, NotificationType.StatusChanged,
                $"Заявка #{ticket.Id} е със статус „{DisplayNames.Status(newStatus)}“", ticket.Id);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task AssignAsync(int ticketId, string? assigneeId, Actor actor, CancellationToken ct = default)
    {
        if (!actor.IsStaff)
        {
            throw new ForbiddenException("Само служителите могат да разпределят заявки.");
        }

        var ticket = await LoadForUpdateAsync(ticketId, actor, ct);
        if (ticket.Status == TicketStatus.Closed)
        {
            throw new BusinessRuleException("Затворена заявка не може да бъде разпределяна.");
        }

        if (assigneeId is not null)
        {
            var isStaff = await UserQueries.StaffUserIds(_db).AnyAsync(id => id == assigneeId, ct)
                && await _db.Users.AnyAsync(u => u.Id == assigneeId && u.IsActive, ct);
            if (!isStaff)
            {
                throw new BusinessRuleException("Заявка може да се разпредели само към активен служител.");
            }
        }

        if (ticket.AssigneeId == assigneeId)
        {
            return;
        }

        var now = Now;
        ticket.History.Add(new TicketHistory
        {
            Action = TicketHistoryAction.Assigned,
            UserId = actor.UserId,
            OldValue = ticket.AssigneeId is null ? null : await UserNameAsync(ticket.AssigneeId, ct),
            NewValue = assigneeId is null ? "(няма)" : await UserNameAsync(assigneeId, ct),
            CreatedAt = now
        });

        ticket.AssigneeId = assigneeId;
        ticket.UpdatedAt = now;

        if (assigneeId is not null && ticket.Status == TicketStatus.New)
        {
            SetStatus(ticket, TicketStatus.Open, actor.UserId, now);
        }

        if (assigneeId is not null && assigneeId != actor.UserId)
        {
            _notifications.Queue(assigneeId, NotificationType.TicketAssigned,
                $"Заявка #{ticket.Id} е разпределена към вас: {ticket.Title}", ticket.Id);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ChangePriorityAsync(int ticketId, int priorityId, Actor actor, CancellationToken ct = default)
    {
        if (!actor.IsStaff)
        {
            throw new ForbiddenException("Само служителите могат да променят приоритета.");
        }

        var ticket = await LoadForUpdateAsync(ticketId, actor, ct);
        if (!TicketWorkflow.IsActive(ticket.Status))
        {
            throw new BusinessRuleException("Приоритетът на решена или затворена заявка не може да се променя.");
        }

        if (ticket.PriorityId == priorityId)
        {
            return;
        }

        var priority = await _db.Priorities.Include(p => p.SlaPolicy)
            .FirstOrDefaultAsync(p => p.Id == priorityId && p.IsActive, ct)
            ?? throw new BusinessRuleException("Изберете валиден приоритет.");
        var policy = priority.SlaPolicy ?? throw new BusinessRuleException("За приоритета няма SLA правило.");

        var now = Now;
        var old = ticket.Priority.Name;

        // Сроковете се преизчисляват от момента на създаване, но първата реакция не се губи.
        var firstResponseDue = ticket.FirstResponseDueAt;
        _sla.ApplyPolicy(ticket, policy, ticket.CreatedAt);
        if (ticket.FirstRespondedAt is not null)
        {
            ticket.FirstResponseDueAt = firstResponseDue;
            ticket.FirstResponseBreached = ticket.FirstRespondedAt > firstResponseDue;
        }

        if (ticket.SlaPausedAt is not null)
        {
            ticket.SlaPausedAt = now;
        }

        ticket.PriorityId = priority.Id;
        ticket.Priority = priority;
        ticket.UpdatedAt = now;
        ticket.History.Add(new TicketHistory
        {
            Action = TicketHistoryAction.PriorityChanged,
            UserId = actor.UserId,
            OldValue = old,
            NewValue = priority.Name,
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ Helpers

    private IReadOnlyList<TicketStatus> AllowedStatusesFor(Ticket ticket, Actor actor, DateTime now)
    {
        if (!actor.IsStaff && ticket.RequesterId != actor.UserId)
        {
            return Array.Empty<TicketStatus>();
        }

        var targets = TicketWorkflow.AllowedTargets(ticket.Status, actor);

        // Заявителят може да отвори повторно затворена заявка само в рамките на определен срок.
        if (!actor.IsStaff && ticket.Status == TicketStatus.Closed && ticket.ClosedAt is { } closedAt &&
            now > closedAt.AddDays(_options.ReopenWindowDays))
        {
            return targets.Where(s => s != TicketStatus.Open).ToList();
        }

        return targets;
    }

    private void SetStatus(Ticket ticket, TicketStatus newStatus, string userId, DateTime now)
    {
        var old = ticket.Status;
        var policy = ticket.Priority.SlaPolicy!;

        // Излизане от пауза.
        if (old == TicketStatus.WaitingOnRequester && newStatus != TicketStatus.WaitingOnRequester)
        {
            _sla.Resume(ticket, policy, now);
        }

        if (TicketWorkflow.IsReopen(old, newStatus))
        {
            ticket.ReopenCount++;
            ticket.ResolvedAt = null;
            ticket.ClosedAt = null;
            _sla.RestartResolution(ticket, policy, now);
            ticket.History.Add(new TicketHistory { Action = TicketHistoryAction.Reopened, UserId = userId, CreatedAt = now });
        }

        switch (newStatus)
        {
            case TicketStatus.WaitingOnRequester:
                _sla.Pause(ticket, now);
                break;

            case TicketStatus.Resolved:
                ticket.ResolvedAt = now;
                ticket.ResolutionBreached = now > ticket.ResolutionDueAt;
                // Ако е решена без отговор, решението се брои и за първа реакция.
                RegisterFirstResponse(ticket, userId, now);
                break;

            case TicketStatus.Closed:
                ticket.ClosedAt = now;
                ticket.ResolvedAt ??= now;
                break;
        }

        ticket.Status = newStatus;
        ticket.UpdatedAt = now;
        ticket.History.Add(new TicketHistory
        {
            Action = TicketHistoryAction.StatusChanged,
            UserId = userId,
            OldValue = DisplayNames.Status(old),
            NewValue = DisplayNames.Status(newStatus),
            CreatedAt = now
        });
    }

    private static void RegisterFirstResponse(Ticket ticket, string userId, DateTime now)
    {
        if (ticket.FirstRespondedAt is not null)
        {
            return;
        }

        ticket.FirstRespondedAt = now;
        ticket.FirstResponseBreached = now > ticket.FirstResponseDueAt;
        ticket.History.Add(new TicketHistory { Action = TicketHistoryAction.FirstResponse, UserId = userId, CreatedAt = now });
    }

    private async Task<Ticket> LoadForUpdateAsync(int ticketId, Actor actor, CancellationToken ct)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Priority).ThenInclude(p => p.SlaPolicy)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        EnsureVisible(ticket, actor);
        return ticket!;
    }

    private static void EnsureVisible(Ticket? ticket, Actor actor)
    {
        // При липса на права връщаме „не е намерена“, за да не издаваме, че заявката съществува.
        if (ticket is null || (!actor.IsStaff && ticket.RequesterId != actor.UserId))
        {
            throw new NotFoundException("Заявката не е намерена.");
        }
    }

    private TicketListItem ToListItem(Ticket t, DateTime now) => new(
        t.Id,
        t.Title,
        t.Status,
        t.Category.Name,
        t.Priority.Name,
        t.Priority.ColorHex,
        t.Priority.Level,
        t.Requester.FullName,
        t.Assignee?.FullName,
        t.CreatedAt,
        t.UpdatedAt,
        t.FirstResponseDueAt,
        t.ResolutionDueAt,
        _sla.EvaluateFirstResponse(t, now),
        _sla.EvaluateResolution(t, now));

    private async Task<string?> UserNameAsync(string userId, CancellationToken ct) =>
        await _db.Users.Where(u => u.Id == userId).Select(u => u.FullName).FirstOrDefaultAsync(ct);

    private async Task NotifyAdminsAsync(string message, int ticketId, NotificationType type, CancellationToken ct)
    {
        var adminIds = await UserQueries.UserIdsInRole(_db, Roles.Admin).ToListAsync(ct);
        foreach (var id in adminIds)
        {
            _notifications.Queue(id, type, message, ticketId);
        }
    }
}
