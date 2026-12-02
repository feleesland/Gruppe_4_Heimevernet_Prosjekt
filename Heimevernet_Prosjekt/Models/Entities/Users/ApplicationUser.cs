using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.Entities
{
    /// <summary>
    /// The user account (Identity), with first and last name shown on the website instead of the email,
    /// and the actor type and skills from «Min side»
    /// </summary>
    /// <seealso href="https://learn.microsoft.com/aspnet/core/security/authentication/add-user-data">Add, download, and delete custom user data</seealso>
    public class ApplicationUser : IdentityUser
    {
        [PersonalData]
        public string FirstName { get; init; } = string.Empty;

        [PersonalData]
        public string LastName { get; init; } = string.Empty;

        [StringLength(60)]
        public string? ActorKind { get; set; }

        [StringLength(200)]
        public string? ActorSkills { get; set; }
    }
}