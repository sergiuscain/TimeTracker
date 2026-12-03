using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeTracker.Core.Entities;

namespace TimeTracker.Infrastructure.Persistence.Configurations;

public class GroupTaskConfiguration : IEntityTypeConfiguration<GroupTask>
{
    public void Configure(EntityTypeBuilder<GroupTask> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ProcessName).IsRequired().HasMaxLength(200);
        b.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
        b.Property(x => x.Id).ValueGeneratedNever();

        // Один и тот же процесс не может быть в одной группе дважды
        b.HasIndex(x => new { x.GroupId, x.ProcessName }).IsUnique();

        // Для быстрого поиска групп по процессам в Tick
        b.HasIndex(x => x.ProcessName);
    }
}