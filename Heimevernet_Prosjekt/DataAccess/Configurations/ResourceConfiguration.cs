using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Heimevernet_Prosjekt.DataAccess.Configurations;

/// <summary>
/// The Resources table (help with AI). Moved out of HeimevernetDbContext.OnModelCreating
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/modeling/#grouping-configuration">Grouping configuration</seealso>
public class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        // Deleted resources are hidden everywhere, but kept in the database - Docs: Global Query Filters
        // https://learn.microsoft.com/ef/core/querying/filters
        builder.HasQueryFilter(r => !r.IsDeleted);

        builder.ToTable("Resources");
        builder.HasKey(resource => resource.Id);
        builder.Property(resource => resource.Name)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(resource => resource.Description)
            .HasMaxLength(2000)
            .IsRequired();
        builder.Property(resource => resource.Type)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(resource => resource.Address)
            .HasMaxLength(200)
            .IsRequired(false);
        builder.Property(resource => resource.City)
            .HasMaxLength(100)
            .IsRequired(false);
        builder.Property(resource => resource.ZipCode)
            .HasMaxLength(6)
            .IsRequired(false);
        builder.Property(resource => resource.OwnerTelephoneNumber)
            .HasMaxLength(20)
            .IsRequired(false);
    }
}