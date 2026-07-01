using AspStudio.Data;
using AspStudio.Hubs;
using AspStudio.Options;
using AspStudio.Repositories;
using AspStudio.Services.Monitoring;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Add Sidebar menu json file
builder.Configuration.AddJsonFile("sidebar.json", optional: true, reloadOnChange: true);

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext();
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var mySqlVersion = Version.Parse(builder.Configuration["Database:MySqlVersion"]!);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(mySqlVersion)));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = true)
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.AddSignalR();

builder.Services.Configure<MonitoringOptions>(builder.Configuration.GetSection("Monitoring"));
builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection("Telegram"));

builder.Services.AddHttpClient("Telegram", client =>
{
    client.BaseAddress = new Uri("https://api.telegram.org/");
});

builder.Services.AddScoped<IMonitoringRepository, MonitoringRepository>();
builder.Services.AddScoped<IMonitoringSettingsService, MonitoringSettingsService>();
builder.Services.AddScoped<IDiagnosticSnapshotService, DiagnosticSnapshotService>();
builder.Services.AddScoped<IHeaderSearchService, HeaderSearchService>();

builder.Services.AddSingleton<IMonitoringState, MonitoringState>();
builder.Services.AddSingleton<IServerMetricsCollector, ServerMetricsCollector>();
builder.Services.AddSingleton<IProcessCollector, ProcessCollector>();
builder.Services.AddSingleton<IWindowsServiceCollector, WindowsServiceCollector>();
builder.Services.AddSingleton<IScheduledTaskCollector, ScheduledTaskCollector>();
builder.Services.AddSingleton<IIisCollector, IisCollector>();
builder.Services.AddSingleton<IEventLogCollector, EventLogCollector>();
builder.Services.AddSingleton<IAlertEvaluator, AlertEvaluator>();
builder.Services.AddSingleton<ITelegramNotifier, TelegramNotifier>();

builder.Services.AddHostedService<ServerMonitoringBackgroundService>();
builder.Services.AddHostedService<PerformanceHistoryBackgroundService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=ServerMonitor}/{action=Index}/{id?}");
app.MapAreaControllerRoute(
    name: "Identity",
    areaName: "Identity",
    pattern: "Identity/{controller=Home}/{action=Index}");
app.MapHub<MonitoringHub>("/monitoringHub");
app.MapRazorPages();

app.Run();
