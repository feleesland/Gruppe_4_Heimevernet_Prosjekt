using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.ViewModels.Account
{
    /// <summary>
    /// The form on «Min side» for changing phone number, actor type and skills
    /// </summary>
    public class EditProfileViewModel
    {
        [Phone(ErrorMessage = "Telefonnummeret er ikke gyldig.")]
        [StringLength(20, ErrorMessage = "Telefonnummeret er for langt.")]
        public string? Phone { get; init; }

        public string? ActorKind { get; set; }

        public List<string> SelectedSkills { get; init; } = new();
    }
}