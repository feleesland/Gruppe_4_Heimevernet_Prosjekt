using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Heimevernet_Prosjekt.DataAccess;

/// <summary>
/// Database tables for resources and login (Identity) - Teacher: HeimevernetDbContext.cs
/// </summary>
public class HeimevernetDbContext(DbContextOptions<HeimevernetDbContext> options)
        : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
{
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<ResourceNeed> ResourceNeeds => Set<ResourceNeed>();
    public DbSet<ResourceType> ResourceTypes => Set<ResourceType>();
    public DbSet<ResourceReport> ResourceReports => Set<ResourceReport>();
    public DbSet<ResourceNeedItem> ResourceNeedItems => Set<ResourceNeedItem>();
    public DbSet<ResourceRequest> ResourceRequests => Set<ResourceRequest>();
    public DbSet<ResourceNeedLog> ResourceNeedLogs => Set<ResourceNeedLog>();
    public DbSet<NeedUpdate> NeedUpdates => Set<NeedUpdate>();
    public DbSet<ResourceCategory> ResourceCategories => Set<ResourceCategory>();
    public DbSet<ResourceAttribute> ResourceAttributes => Set<ResourceAttribute>();
    public DbSet<ResourceAttributeValue> ResourceAttributeValues => Set<ResourceAttributeValue>();
    public DbSet<PermanentMapMarker> PermanentMapMarkers => Set<PermanentMapMarker>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Each table is set up in its own class in DataAccess/Configurations (IEntityTypeConfiguration)
        // Docs: Grouping configuration - https://learn.microsoft.com/ef/core/modeling/#grouping-configuration
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HeimevernetDbContext).Assembly);
    }
}