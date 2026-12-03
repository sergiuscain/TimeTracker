using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TimeTracker.Core.Entities;

namespace TimeTracker.Infrastructure.Persistence.Configurations;

public class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(100);
        b.Property(x => x.Color).IsRequired().HasMaxLength(9);
        b.Property(x => x.Id).ValueGeneratedNever();

        // Soft delete: удалённые группы по умолчанию не видны
        b.HasQueryFilter(x => !x.IsDeleted);

        b.HasMany(x => x.Tasks)
         .WithOne(x => x.Group)
         .HasForeignKey(x => x.GroupId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}