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
        policy.WithOrigins(
                "http://localhost:5173",   // Порт, на котором работает Vite (фронтенд)
                "http://127.0.0.1:5173",
                "tauri://localhost",        // Для продакшн-сборки Tauri
                "http://tauri.localhost"    // Альтернативный протокол Tauri v2
              )
              .AllowAnyHeader()
              .AllowAnyMethod());
});
builder.Services.Configure<TimeTrackerOptions>(
    builder.Configuration.GetSection("TimeTracker"));
builder.Services.AddInfrastructure(
    builder.Configuration.GetConnectionString("Default")!);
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
    db.Database.EnsureCreated();
}
app.Run();
