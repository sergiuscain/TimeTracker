using Microsoft.EntityFrameworkCore;
using TimeTracker.Core.Entities;

namespace TimeTracker.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupTask> GroupTasks => Set<GroupTask>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<DiscoveredApplication> DiscoveredApplications => Set<DiscoveredApplication>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(LegacyApplicationNameFunction.Instance);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.Entity<DiscoveredApplication>().HasKey(app => app.ProcessName);
        base.OnModelCreating(modelBuilder);
    }
}
