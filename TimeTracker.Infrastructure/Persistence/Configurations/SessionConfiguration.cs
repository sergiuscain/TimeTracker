using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeTracker.Core.Entities;

namespace TimeTracker.Infrastructure.Persistence.Configurations;

public class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.StartedAt).IsRequired();
        b.Property(x => x.LastHeartbeatAt).IsRequired();
        b.Property(x => x.ProcessName).IsRequired().HasMaxLength(256);
        b.Property(x => x.BrowserFallbackProcessName).HasMaxLength(256);
        b.Property(x => x.DisplayName).HasMaxLength(512);
        b.Property(x => x.Id).ValueGeneratedNever();

        // Быстрый поиск активных сессий (GetActiveAsync)
        b.HasIndex(x => x.IsActive);

        // Поиск диапазона для статистики
        b.HasIndex(x => new { x.ProcessName, x.StartedAt });

        // Инвариант: одна активная сессия на процесс
        b.HasIndex(x => x.ProcessName)
            .HasFilter("\"IsActive\" = true")
            .IsUnique();
    }
}