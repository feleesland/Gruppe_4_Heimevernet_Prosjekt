using Heimevernet_Prosjekt.Models.Entities;
using Microsoft.AspNetCore.Identity;

namespace Heimevernet_Prosjekt.Services;

/// <summary>
/// Finds the owners of resources, each one only once per page (help with AI).
/// Used by NeedOverviewBuilder and NeedLinesBuilder, which used to have the same code twice
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/security/authentication/identity">Introduction to Identity on ASP.NET Core</seealso>
public class OwnerLookup(UserManager<ApplicationUser> userManager)
{
    private readonly Dictionary<string, ApplicationUser?> _owners = new();

    // The owner, or null when the resource has no owner (or it is deleted)
    public async Task<ApplicationUser?> FindAsync(string? ownerId)
    {
        if (string.IsNullOrEmpty(ownerId)) return null;
        if (!_owners.TryGetValue(ownerId, out var owner))
        {
            owner = await userManager.FindByIdAsync(ownerId);
            _owners[ownerId] = owner;
        }
        return owner;
    }

    // "Ola Nordmann", the email when there is no name, or "Ukjent eier"
    public static string NameOf(ApplicationUser? owner) =>
        owner == null ? "Ukjent eier"
        : $"{owner.FirstName} {owner.LastName}".Trim() is { Length: > 0 } name ? name : owner.Email ?? "Ukjent eier";
}