using Scalar.AspNetCore;
using TimeTracker.Core.Abstractions;
using TimeTracker.Infrastructure;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddInfrastructure(
    builder.Configuration.GetConnectionString("Default")!);
builder.Services.AddOpenApi();

WebApplication app = builder.Build();
IProcessWatcher watcher = app.Services.GetRequiredService<IProcessWatcher>();
IReadOnlyCollection<RunningProcess> procs = watcher.GetRunningProcesses();
Console.WriteLine($"Процессов: {procs.Count}, первые 10: {string.Join(", ", procs.Take(10).Select(p => p.ProcessName))}");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
