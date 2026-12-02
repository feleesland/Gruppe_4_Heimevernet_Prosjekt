namespace Heimevernet_Prosjekt.Models.ViewModels.Admin
{
    /// <summary>
    /// One row on the admin page: name, email and role
    /// </summary>
    public class UserRoleViewModel
    {
        public string UserId { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Role { get; init; } = string.Empty;
    }
}