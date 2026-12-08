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
        policy.SetIsOriginAllowed(origin =>
            origin.StartsWith("http://localhost") ||
            origin.StartsWith("http://127.0.0.1") ||
            origin.StartsWith("tauri://localhost") ||
            origin.StartsWith("http://tauri.localhost"))
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});
builder.Services.Configure<TimeTrackerOptions>(
    builder.Configuration.GetSection("TimeTracker"));

// Получаем connection string из конфига
string connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Data Source=timetracker.db";

// Если путь относительный — резолвим в AppData\Roaming\TimeTracker
string dbFileName = connectionString.Replace("Data Source=", "").Trim();
if (!Path.IsPathRooted(dbFileName))
{
    string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    string appFolder = Path.Combine(appDataPath, "TimeTracker");
    connectionString = $"Data Source={Path.Combine(appFolder, dbFileName)}";
}

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddHostedService<MonitoringWorker>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IStatsService, StatsService>();
builder.Services.AddSingleton<ActiveProcessTracker>();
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
app.MapControllers();

using (IServiceScope scope = app.Services.CreateScope())
{
    AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}
app.Run();