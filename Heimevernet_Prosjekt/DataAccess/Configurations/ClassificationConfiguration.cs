using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Heimevernet_Prosjekt.DataAccess.Configurations;

/// <summary>
/// "Ny ressurs" step by step: categories -> types -> questions -> answers (help with AI).
/// Moved out of HeimevernetDbContext.OnModelCreating
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/modeling/relationships/one-to-many">Relationships (one-to-many)</seealso>
public class ResourceCategoryConfiguration : IEntityTypeConfiguration<ResourceCategory>
{
    public void Configure(EntityTypeBuilder<ResourceCategory> builder)
    {
        builder.ToTable("ResourceCategories");
        builder.Property(category => category.Name).HasMaxLength(100).IsRequired();
        builder.Property(category => category.Icon).HasMaxLength(50);
        builder.HasMany(category => category.Types)
            .WithOne(type => type.Category)
            .HasForeignKey(type => type.CategoryId)
            .OnDelete(DeleteBehavior.SetNull); // deleting a category keeps its types
    }
}

public class ResourceAttributeConfiguration : IEntityTypeConfiguration<ResourceAttribute>
{
    public void Configure(EntityTypeBuilder<ResourceAttribute> builder)
    {
        builder.ToTable("ResourceAttributes");
        builder.Property(attribute => attribute.Label).HasMaxLength(100).IsRequired();
        builder.Property(attribute => attribute.Options).HasMaxLength(500);
        builder.Property(attribute => attribute.Unit).HasMaxLength(20);
        builder.Property(attribute => attribute.Kind).HasConversion<string>().HasMaxLength(20); // "YesNo" in the database, easy to read
        builder.HasOne(attribute => attribute.ResourceType)
            .WithMany(type => type.Attributes)
            .HasForeignKey(attribute => attribute.ResourceTypeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>
/// Configures the Entity Framework Core mapping for resource attribute values.
/// </summary>
/// <remarks>Maps resource attribute values to the ResourceAttributeValues table, applies a query filter for
/// deleted resources, enforces required values up to 200 characters, and configures unique resource-question pairs and
/// related entity deletion behavior.</remarks>
public class ResourceAttributeValueConfiguration : IEntityTypeConfiguration<ResourceAttributeValue>
{
    public void Configure(EntityTypeBuilder<ResourceAttributeValue> builder)
    {
        // Answers of a soft-deleted resource are hidden too, otherwise EF warns about the query filter
        builder.HasQueryFilter(value => !value.Resource.IsDeleted);

        builder.ToTable("ResourceAttributeValues");
        builder.Property(value => value.Value).HasMaxLength(200).IsRequired();
        // One answer per question per resource
        builder.HasIndex(value => new { value.ResourceId, value.ResourceAttributeId }).IsUnique();
        builder.HasOne(value => value.Resource)
            .WithMany()
            .HasForeignKey(value => value.ResourceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(value => value.ResourceAttribute)
            .WithMany()
            .HasForeignKey(value => value.ResourceAttributeId)
            .OnDelete(DeleteBehavior.Restrict); // questions are hidden, not deleted, so answers are kept
    }
}