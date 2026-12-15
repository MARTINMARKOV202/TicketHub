using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TicketHub.Data;
using TicketHub.Data.Entities;
using TicketHub.Services;
using TicketHub.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- Data access
// Връзката към базата идва от конфигурацията. За разработка – LocalDB (appsettings.Development.json)
// или User Secrets; в продукция – от променлива на средата ConnectionStrings__DefaultConnection.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Липсва ConnectionStrings:DefaultConnection.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

// Бисквитките се изпращат само по HTTPS. Изключение: локална разработка по HTTP.
var cookieSecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

// ---------------------------------------------------------------- Identity
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>()
    .AddErrorDescriber<BulgarianIdentityErrorDescriber>();

// Защитени сесийни бисквитки: HttpOnly, само през HTTPS, SameSite=Lax, плъзгащо изтичане.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "TicketHub.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Error/403";
});

// Промяна на ролята или деактивиране -> бисквитката се проверява отново до 1 минута.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "TicketHub.Antiforgery";
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.HttpOnly = true;
});

// ---------------------------------------------------------------- Session (временни съобщения, филтри)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "TicketHub.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.IdleTimeout = TimeSpan.FromMinutes(30);
});

// ---------------------------------------------------------------- Business layer
builder.Services.AddTicketHubServices(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddScoped<DatabaseSeeder>();

// ---------------------------------------------------------------- MVC
builder.Services
    .AddControllersWithViews(options =>
    {
        // Всички POST заявки изискват antiforgery токен (защита от CSRF).
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        options.Filters.Add<ServiceExceptionFilter>();
        // Задължителните полета се маркират изрично с [Required] (с български съобщения).
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        BulgarianModelBindingMessages.Apply(options.ModelBindingMessageProvider);
    });

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var bg = new CultureInfo("bg-BG");
    options.DefaultRequestCulture = new RequestCulture(bg);
    options.SupportedCultures = new[] { bg };
    options.SupportedUICultures = new[] { bg };
});

// Кирилицата се извежда като текст, а не като &#x...; – специалните HTML символи (<, >, &, ") пак се кодират.
builder.Services.AddWebEncoders(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// Ограничаване на опитите за вход (защита от brute force).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("login", limiter =>
    {
        limiter.PermitLimit = builder.Configuration.GetValue("RateLimiting:LoginPermitLimit", 10);
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();

var app = builder.Build();

// ---------------------------------------------------------------- Database (миграции + seed)
await app.InitializeDatabaseAsync();

// ---------------------------------------------------------------- HTTP pipeline
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Error/500");
    app.UseHsts();
}

// Персонализирани страници за 403, 404 и др.
app.UseStatusCodePagesWithReExecute("/Error/{0}");

app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseRequestLocalization();
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseSession();

app.MapStaticAssets();
app.MapHealthChecks("/health");

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

/// <summary>Нужен е за интеграционните тестове (WebApplicationFactory).</summary>
public partial class Program;
