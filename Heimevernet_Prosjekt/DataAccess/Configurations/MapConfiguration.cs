using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Heimevernet_Prosjekt.DataAccess.Configurations;

/// <summary>
/// The fixed places on the map: police, fire station and hospital (help with AI).
/// Moved out of HeimevernetDbContext.OnModelCreating
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/modeling/data-seeding">Data seeding</seealso>
public class PermanentMapMarkerConfiguration : IEntityTypeConfiguration<PermanentMapMarker>
{
    public void Configure(EntityTypeBuilder<PermanentMapMarker> builder)
    {
        builder.ToTable("PermanentMapMarkers");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Type)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.IconType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(1000);

        builder.HasData(

            new PermanentMapMarker
            {
                Id = 1,
                CreatedAt = new DateTime(2026, 11, 12, 20, 18, 56, DateTimeKind.Utc), // fixed date: DateTime.UtcNow in seed data changes the model on every start (help with AI)
                Name = "Kristiansand Politistasjon",
                Type = "Politi",
                IconType = "police",
                Description = "Politistasjon",
                Latitude = 58.146,
                Longitude = 7.996
            },

            new PermanentMapMarker
            {
                Id = 2,
                CreatedAt = new DateTime(2026, 11, 12, 20, 18, 56, DateTimeKind.Utc), // fixed date: DateTime.UtcNow in seed data changes the model on every start (help with AI)
                Name = "Kristiansand Brannstasjon",
                Type = "Brann",
                IconType = "firestation",
                Description = "Brannstasjon",
                Latitude = 58.169,
                Longitude = 8.019
            },

            new PermanentMapMarker
            {
                Id = 3,
                CreatedAt = new DateTime(2026, 11, 12, 20, 18, 56, DateTimeKind.Utc), // fixed date: DateTime.UtcNow in seed data changes the model on every start (help with AI)
                Name = "Sørlandet Sykehus Kristiansand",
                Type = "Sykehus",
                IconType = "hospital",
                Description = "Akuttsykehus",
                Latitude = 58.156,
                Longitude = 7.978
            }
        );
    }
}