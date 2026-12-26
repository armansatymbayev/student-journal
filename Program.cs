using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StudentJournal.Data;
using StudentJournal.Models;
using StudentJournal.Services;

// Русские форматы чисел и дат: 4,12 и 91,4%
var ru = new CultureInfo("ru-RU");
CultureInfo.DefaultThreadCurrentCulture = ru;
CultureInfo.DefaultThreadCurrentUICulture = ru;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(BuildConnectionString(builder.Configuration))
        // снимок модели для миграции DesignFields правился вручную
        .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = false; // в макете три правила: длина, цифра, заглавная
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders(); // нужны для сброса пароля

// Ссылка для сброса пароля действует 24 часа (как в макете)
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(24));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "StudentJournal.Auth";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// Вход через Google — включается, только если заданы ключи
// (Authentication__Google__ClientId и Authentication__Google__ClientSecret в переменных окружения Render).
var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret))
{
    builder.Services.AddAuthentication().AddGoogle(options =>
    {
        options.ClientId = googleId;
        options.ClientSecret = googleSecret;
    });
}

// Письма: если задан ключ Brevo — реальная отправка по HTTPS, иначе вывод в лог (разработка)
if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:Brevo:ApiKey"])
    && !string.IsNullOrWhiteSpace(builder.Configuration["Email:From"]))
    builder.Services.AddHttpClient<IEmailSender, BrevoEmailSender>();
else
    builder.Services.AddScoped<IEmailSender, ConsoleEmailSender>();
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddScoped<AnalyticsService>();
builder.Services.AddScoped<StudentDashboardService>();
builder.Services.AddScoped<StudentPagesService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<TeacherService>();
builder.Services.AddScoped<CuratorService>();
builder.Services.AddScoped<AdminPagesService>();
builder.Services.AddScoped<UserAdminService>();
builder.Services.AddScoped<ScheduleEditService>();
builder.Services.AddScoped<StudentCardService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<ReportService>();

builder.Services.AddControllersWithViews();
// Сжатие страниц, стилей и скриптов
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);
if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("SeedDemoData"))
{
    await DemoDataSeeder.SeedAsync(app.Services); // демо-данные для разработки и защиты
    await DemoDataFill.FillAsync(app.Services);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseResponseCompression();
app.UseStaticFiles(new StaticFileOptions
{
    // Файлы с ?v=… меняют адрес при каждом изменении, поэтому браузер может хранить их долго
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl =
        ctx.Context.Request.Query.ContainsKey("v") ? "public, max-age=31536000, immutable" : "public, max-age=86400"
});
// После изменения данных цифра «Зона риска» в меню пересчитывается заново
app.Use(async (context, next) =>
{
    await next();
    if (!HttpMethods.IsGet(context.Request.Method)) RiskBadgeCache.Clear();
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Напоминания о парах: раз в день вызывает GitHub Actions (.github/workflows/reminders.yml)
app.MapPost("/tasks/lesson-reminders", async (HttpRequest request, IConfiguration config, NotificationService notifications) =>
{
    var key = config["Reminders:Key"];
    var given = request.Headers["X-Reminder-Key"].ToString();
    if (string.IsNullOrWhiteSpace(key) || !CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(given)))
        return Results.NotFound();

    var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)); // колледж работает по UTC+5
    return Results.Ok(new { sent = await notifications.SendLessonRemindersAsync(today) });
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Строка подключения: локально из appsettings, на хостинге (Render и т.п.) из переменной DATABASE_URL
static string BuildConnectionString(IConfiguration config)
{
    var url = config["DATABASE_URL"];
    if (string.IsNullOrWhiteSpace(url))
        return config.GetConnectionString("DefaultConnection")
               ?? throw new InvalidOperationException("Не задана строка подключения к БД (DATABASE_URL или ConnectionStrings:DefaultConnection).");

    var uri = new Uri(url);
    var userInfo = uri.UserInfo.Split(':', 2);
    return new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
        SslMode = Npgsql.SslMode.Prefer
    }.ConnectionString;
}
