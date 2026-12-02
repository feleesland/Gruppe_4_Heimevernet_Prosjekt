using System.ComponentModel.DataAnnotations;


namespace Heimevernet_Prosjekt.Models.ViewModels.Account;

/// <summary>
/// The login form: email, password, "Husk meg" and the page to go back to
/// </summary>
public sealed class LoginViewModel
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; init; } = string.Empty;

    [Display(Name = "Husk meg")]
    public bool RememberMe { get; init; }

    public string? ReturnUrl { get; init; }
}