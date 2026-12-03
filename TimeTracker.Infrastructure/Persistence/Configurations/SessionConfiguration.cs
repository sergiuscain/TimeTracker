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

        b.HasOne(x => x.Group)
         .WithMany()
         .HasForeignKey(x => x.GroupId)
         .OnDelete(DeleteBehavior.Restrict); // нельзя удалить группу, если есть сессии
        b.Property(x => x.Id).ValueGeneratedNever();

        // Быстрый поиск активных сессий (GetActiveAsync)
        b.HasIndex(x => x.IsActive);

        // Поиск диапазона для статистики
        b.HasIndex(x => new { x.GroupId, x.StartedAt });

        // Инвариант: одна активная сессия на группу
        b.HasIndex(x => x.GroupId)
         .HasFilter("\"IsActive\" = 1")
         .IsUnique();
    }
}