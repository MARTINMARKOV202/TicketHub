using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TicketHub.Services.Admin;
using TicketHub.Services.Attachments;
using TicketHub.Services.Common;
using TicketHub.Services.Notifications;
using TicketHub.Services.Sla;
using TicketHub.Services.Tickets;

namespace TicketHub.Services;

public static class ServiceCollectionExtensions
{
    /// <summary>Регистрира всички услуги от бизнес слоя в DI контейнера.</summary>
    public static IServiceCollection AddTicketHubServices(this IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        services.Configure<SlaOptions>(configuration.GetSection(SlaOptions.SectionName));
        services.Configure<TicketOptions>(configuration.GetSection(TicketOptions.SectionName));
        services.Configure<AttachmentOptions>(configuration.GetSection(AttachmentOptions.SectionName));
        services.PostConfigure<AttachmentOptions>(o =>
        {
            if (o.AllowedExtensions.Length == 0)
            {
                o.AllowedExtensions = AttachmentOptions.DefaultExtensions;
            }
        });

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISlaStrategyFactory, SlaStrategyFactory>();

        services.AddScoped<ISlaService, SlaService>();
        services.AddScoped<IAssignmentStrategy, LeastLoadedAssignmentStrategy>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<IAttachmentService, AttachmentService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IPriorityService, PriorityService>();

        var storagePath = configuration[$"{AttachmentOptions.SectionName}:StoragePath"] ?? "App_Data/uploads";
        var root = Path.IsPathRooted(storagePath) ? storagePath : Path.Combine(contentRoot, storagePath);
        services.AddSingleton<IFileStorage>(_ => new LocalFileStorage(root));

        return services;
    }
}
