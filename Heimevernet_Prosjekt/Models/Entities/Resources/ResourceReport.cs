using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.Entities;

/// <summary>
/// A message from an operator to admin about a resource (e.g. "wrong address, please edit")
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/modeling/">Creating and configuring a model (EF Core)</seealso>
public class ResourceReport
{
    public int Id { get; init; }

    public int ResourceId { get; init; }

    // Who sent the message (AspNetUsers.Id) and their email, so admin can see it even if the account is deleted later
    public string ReporterId { get; init; } = string.Empty;
    public string ReporterEmail { get; init; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Message { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    // Set when admin marks the message as solved; null = still open
    public DateTime? ResolvedAt { get; set; }
}