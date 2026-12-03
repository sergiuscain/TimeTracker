using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TimeTracker.Core.Abstractions;
using TimeTracker.Infrastructure.Persistence;

namespace TimeTracker.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(opts =>
            opts.UseSqlite(connectionString));

        services.AddScoped<IGroupRepository, Repositories.GroupRepository>();
        services.AddScoped<ISessionRepository, Repositories.SessionRepository>();
        services.AddSingleton<IProcessWatcher, ProcessWatcher.WindowsProcessWatcher>();

        return services;
    }
}