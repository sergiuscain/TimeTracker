using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using TimeTracker.Api;
using TimeTracker.Api.Middleware;
using TimeTracker.Api.Workers;
using TimeTracker.Core;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure;
using TimeTracker.Infrastructure.Persistence;

// Создаём конфиг пользователя и папку AppData\Roaming\TimeTracker
string configPath = ConfigHelper.EnsureConfigExists();

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Добавляем внешний конфиг (переопределяет значения из appsettings.json)
builder.Configuration.AddJsonFile(configPath, optional: true, reloadOnChange: true);

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddCors(opts =>
{
    opts.AddPolicy("Frontend", policy =>
        policy.WithOrigins(
            "http://localhost:5173",
            "http://127.0.0.1:5173",
            "tauri://localhost",
            "http://tauri.localhost")
        .AllowAnyHeader()
        .AllowAnyMethod());
});
builder.Services.Configure<TimeTrackerOptions>(
    builder.Configuration.GetSection("TimeTracker"));

// Получаем connection string из конфига
string connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Data Source=timetracker.db";

string configuredAtStartup = connectionString;

// Если путь относительный — резолвим в AppData\Roaming\TimeTracker
string dbFileName = connectionString.Replace("Data Source=", "").Trim();
if (!Path.IsPathRooted(dbFileName))
{
    string configFolder = Path.GetDirectoryName(configPath)!;
    connectionString = $"Data Source={Path.Combine(configFolder, dbFileName)}";
}

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddHostedService<MonitoringWorker>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IStatsService, StatsService>();
builder.Services.AddSingleton<ActiveProcessTracker>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new SemaphoreSlim(1, 1));
builder.Services.AddOpenApi();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(opts =>
{
    opts.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.UseCors("Frontend");
app.UseHttpsRedirection();
app.UseAuthorization();
app.UseMiddleware<ExceptionHandlingMiddleware>();
// Serialize mutations with the monitor; restore replaces the entire logical dataset.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method)) { await next(); return; }
    var gate = context.RequestServices.GetRequiredService<SemaphoreSlim>();
    await gate.WaitAsync(context.RequestAborted);
    try
    {
        if (context.Request.Path.StartsWithSegments("/api/backups") &&
            TimeTracker.Api.Controllers.SettingsController.Current().ConnectionString != configuredAtStartup)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new { error = "Путь к базе изменён. Сначала перезапустите TimeTracker." });
            return;
        }
        await next();
    }
    finally { gate.Release(); }
});
app.MapControllers();

using (IServiceScope scope = app.Services.CreateScope())
{
    AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}
app.Run();