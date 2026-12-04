using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using TimeTracker.Api.Middleware;
using TimeTracker.Api.Workers;
using TimeTracker.Core;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure;
using TimeTracker.Infrastructure.Persistence;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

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
        .AllowCredentials()); // Важно для некоторых запросов
});
builder.Services.Configure<TimeTrackerOptions>(
    builder.Configuration.GetSection("TimeTracker"));
// 1. Определяем безопасную папку для базы данных (AppData\Roaming\TimeTracker)
string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
string dbFolder = Path.Combine(appDataPath, "TimeTracker");

// 2. Создаем папку, если её нет (это не вызовет ошибку, если она уже есть)
Directory.CreateDirectory(dbFolder);

// 3. Формируем полный путь к файлу БД
string dbPath = Path.Combine(dbFolder, "timetracker.db");
string connectionString = $"Data Source={dbPath}";

// 4. Передаем этот путь в инфраструктуру
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddHostedService<MonitoringWorker>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IStatsService, StatsService>();
builder.Services.AddOpenApi();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(opts =>
{
    opts.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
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
