using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services.Common;
using TicketHub.Services.Tickets;

namespace TicketHub.Services.Attachments;

/// <summary>Файл, качен от потребителя (без зависимост от ASP.NET IFormFile).</summary>
public record UploadedFile(string FileName, string ContentType, long Length, Func<Stream> OpenReadStream);

public record AttachmentDownload(string FileName, string ContentType, Stream Content);

/// <summary>
/// Проверки на прикачените файлове. Отделени са в статичен клас,
/// за да могат да се тестват без файлова система.
/// </summary>
public static class AttachmentRules
{
    public static string? Validate(UploadedFile file, AttachmentOptions options)
    {
        if (file.Length <= 0)
        {
            return $"Файлът „{file.FileName}“ е празен.";
        }

        if (file.Length > options.MaxFileSizeBytes)
        {
            return $"Файлът „{file.FileName}“ е по-голям от {options.MaxFileSizeBytes / 1024 / 1024} MB.";
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) || !options.AllowedExtensions.Contains(extension))
        {
            return $"Файлове от тип „{extension}“ не са позволени. Позволени: {string.Join(", ", options.AllowedExtensions)}.";
        }

        return null;
    }

    /// <summary>Премахва пътища и опасни символи от името на файла.</summary>
    public static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }

        name = name.Trim();
        if (name.Length > 200)
        {
            var ext = Path.GetExtension(name);
            name = name[..(200 - ext.Length)] + ext;
        }

        return string.IsNullOrEmpty(name) ? "file" : name;
    }
}

/// <summary>Абстракция за съхранение на файлове – позволява тестове без диск.</summary>
public interface IFileStorage
{
    Task SaveAsync(string storedName, Stream content, CancellationToken ct = default);

    Stream? OpenRead(string storedName);
}

public class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(string root)
    {
        _root = root;
        Directory.CreateDirectory(_root);
    }

    public async Task SaveAsync(string storedName, Stream content, CancellationToken ct = default)
    {
        await using var target = File.Create(PathFor(storedName));
        await content.CopyToAsync(target, ct);
    }

    public Stream? OpenRead(string storedName)
    {
        var path = PathFor(storedName);
        return File.Exists(path) ? File.OpenRead(path) : null;
    }

    private string PathFor(string storedName)
    {
        // Името се генерира от нас (Guid), но проверяваме и тук срещу path traversal.
        var full = Path.GetFullPath(Path.Combine(_root, storedName));
        if (!full.StartsWith(Path.GetFullPath(_root), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Невалиден път до файл.");
        }

        return full;
    }
}

public interface IAttachmentService
{
    Task AddAsync(int ticketId, IReadOnlyList<UploadedFile> files, Actor actor, CancellationToken ct = default);

    Task<AttachmentDownload> DownloadAsync(int attachmentId, Actor actor, CancellationToken ct = default);
}

public class AttachmentService : IAttachmentService
{
    private readonly ApplicationDbContext _db;
    private readonly IFileStorage _storage;
    private readonly ITicketService _tickets;
    private readonly TimeProvider _clock;
    private readonly AttachmentOptions _options;

    public AttachmentService(
        ApplicationDbContext db,
        IFileStorage storage,
        ITicketService tickets,
        TimeProvider clock,
        IOptions<AttachmentOptions> options)
    {
        _db = db;
        _storage = storage;
        _tickets = tickets;
        _clock = clock;
        _options = options.Value;
    }

    public async Task AddAsync(int ticketId, IReadOnlyList<UploadedFile> files, Actor actor, CancellationToken ct = default)
    {
        if (files.Count == 0)
        {
            return;
        }

        if (files.Count > _options.MaxFilesPerUpload)
        {
            throw new BusinessRuleException($"Може да прикачите най-много {_options.MaxFilesPerUpload} файла наведнъж.");
        }

        if (!await _tickets.CanViewAsync(ticketId, actor, ct))
        {
            throw new NotFoundException("Заявката не е намерена.");
        }

        var ticket = await _db.Tickets.FirstAsync(t => t.Id == ticketId, ct);
        if (ticket.Status == TicketStatus.Closed)
        {
            throw new BusinessRuleException("Към затворена заявка не могат да се прикачват файлове.");
        }

        foreach (var file in files)
        {
            var error = AttachmentRules.Validate(file, _options);
            if (error is not null)
            {
                throw new BusinessRuleException(error);
            }
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        foreach (var file in files)
        {
            var safeName = AttachmentRules.SafeFileName(file.FileName);
            var storedName = $"{Guid.NewGuid():N}{Path.GetExtension(safeName).ToLowerInvariant()}";

            await using (var stream = file.OpenReadStream())
            {
                await _storage.SaveAsync(storedName, stream, ct);
            }

            _db.TicketAttachments.Add(new TicketAttachment
            {
                TicketId = ticketId,
                UploadedById = actor.UserId,
                FileName = safeName,
                StoredFileName = storedName,
                ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
                SizeBytes = file.Length,
                UploadedAt = now
            });

            _db.TicketHistory.Add(new TicketHistory
            {
                TicketId = ticketId,
                UserId = actor.UserId,
                Action = TicketHistoryAction.AttachmentAdded,
                NewValue = safeName.Length > 200 ? safeName[..200] : safeName,
                CreatedAt = now
            });
        }

        ticket.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AttachmentDownload> DownloadAsync(int attachmentId, Actor actor, CancellationToken ct = default)
    {
        var attachment = await _db.TicketAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == attachmentId, ct);
        if (attachment is null || !await _tickets.CanViewAsync(attachment.TicketId, actor, ct))
        {
            throw new NotFoundException("Файлът не е намерен.");
        }

        var stream = _storage.OpenRead(attachment.StoredFileName)
            ?? throw new NotFoundException("Файлът липсва на сървъра.");

        return new AttachmentDownload(attachment.FileName, attachment.ContentType, stream);
    }
}
