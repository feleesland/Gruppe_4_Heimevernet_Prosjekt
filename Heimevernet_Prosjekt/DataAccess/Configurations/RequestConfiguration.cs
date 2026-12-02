using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Heimevernet_Prosjekt.DataAccess.Configurations;

/// <summary>
/// The ResourceRequests table: the requests to owners (help with AI).
/// Moved out of HeimevernetDbContext.OnModelCreating
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/modeling/#grouping-configuration">Grouping configuration</seealso>
public class ResourceRequestConfiguration : IEntityTypeConfiguration<ResourceRequest>
{
    public void Configure(EntityTypeBuilder<ResourceRequest> builder)
    {
        // Requests of a soft-deleted need are hidden too (same as the lines)
        builder.HasQueryFilter(request => !request.ResourceNeedItem.ResourceNeed.IsDeleted);

        builder.ToTable("ResourceRequests");
        builder.HasKey(request => request.Id);

        // One line has many requests - Docs: Relationships (one-to-many)
        // https://learn.microsoft.com/ef/core/modeling/relationships/one-to-many
        builder.HasOne(request => request.ResourceNeedItem)
            .WithMany(item => item.Requests)
            .HasForeignKey(request => request.ResourceNeedItemId)
            .OnDelete(DeleteBehavior.Cascade);

        // Quick lookup of "is this resource already asked for / in use?"
        builder.HasIndex(request => request.ResourceId);

        builder.Property(request => request.Comment).HasMaxLength(500);
    }
}