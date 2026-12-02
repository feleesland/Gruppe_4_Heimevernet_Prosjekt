using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Heimevernet_Prosjekt.DataAccess.Configurations;

/// <summary>
/// The tables for needs (help with AI): the need, its lines, its log and "Info til innbyggere".
/// Moved out of HeimevernetDbContext.OnModelCreating
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/modeling/#grouping-configuration">Grouping configuration</seealso>
public class ResourceNeedConfiguration : IEntityTypeConfiguration<ResourceNeed>
{
    public void Configure(EntityTypeBuilder<ResourceNeed> builder)
    {
        builder.HasQueryFilter(r => !r.IsDeleted);

        builder.ToTable("ResourceNeeds");
        builder.HasKey(resourceneed => resourceneed.Id);
        builder.Property(resourceneed => resourceneed.Name)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(resourceneed => resourceneed.Description)
            .HasMaxLength(2000)
            .IsRequired();
        builder.Property(resourceneed => resourceneed.Type)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(resourceneed => resourceneed.Address)
            .HasMaxLength(200)
            .IsRequired(false);
        builder.Property(resourceneed => resourceneed.City)
            .HasMaxLength(100)
            .IsRequired(false);
        builder.Property(resourceneed => resourceneed.ZipCode)
            .HasMaxLength(6)
            .IsRequired(false);

        // Existing needs get 2 km in the migration; new needs get what the operator picks in the form
        builder.Property(resourceneed => resourceneed.RadiusKm)
            .HasDefaultValue(2.0);
        builder.Property(resourceneed => resourceneed.MeetingPointName).HasMaxLength(200); // Kontaktpunkt

        // One need has many lines; deleting a need deletes its lines - Docs: Relationships (one-to-many)
        // https://learn.microsoft.com/ef/core/modeling/relationships/one-to-many
        builder.HasMany(resourceneed => resourceneed.Items)
            .WithOne(item => item.ResourceNeed)
            .HasForeignKey(item => item.ResourceNeedId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ResourceNeedItemConfiguration : IEntityTypeConfiguration<ResourceNeedItem>
{
    public void Configure(EntityTypeBuilder<ResourceNeedItem> builder)
    {
        // Lines of a soft-deleted need are hidden too, otherwise EF warns about the query filter
        builder.HasQueryFilter(item => !item.ResourceNeed.IsDeleted);

        builder.ToTable("ResourceNeedItems");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Type)
            .HasMaxLength(100)
            .IsRequired();
    }
}

/// <summary>
/// The log is never deleted, not even when the need is deleted - it is history
/// </summary>
public class ResourceNeedLogConfiguration : IEntityTypeConfiguration<ResourceNeedLog>
{
    public void Configure(EntityTypeBuilder<ResourceNeedLog> builder)
    {
        builder.ToTable("ResourceNeedLogs");
        builder.HasIndex(log => log.ResourceNeedId);
    }
}

/// <summary>
/// "Info til innbyggere": public updates on a need, newest first
/// </summary>
public class NeedUpdateConfiguration : IEntityTypeConfiguration<NeedUpdate>
{
    public void Configure(EntityTypeBuilder<NeedUpdate> builder)
    {
        builder.ToTable("NeedUpdates");
        builder.Property(update => update.Text).HasMaxLength(300).IsRequired();
        builder.Property(update => update.UserName).HasMaxLength(256);
        builder.HasIndex(update => update.ResourceNeedId);
    }
}