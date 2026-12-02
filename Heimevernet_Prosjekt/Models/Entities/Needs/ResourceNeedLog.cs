using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.Entities;

/// <summary>
/// One line in the need's log: who did what, and when.
/// The name is saved as text, so the log still shows who it was if the user is deleted later.
/// </summary>
public class ResourceNeedLog
{
    public int Id { get; init; }

    public int ResourceNeedId { get; init; }

    public DateTime At { get; init; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string UserId { get; init; } = string.Empty;

    [MaxLength(256)]
    public string UserName { get; init; } = string.Empty;

    [Required, MaxLength(500)]
    public string Text { get; init; } = string.Empty;
}