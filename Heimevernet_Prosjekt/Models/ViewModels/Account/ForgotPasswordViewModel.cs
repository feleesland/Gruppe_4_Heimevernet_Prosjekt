using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.ViewModels.Account;

/// <summary>
/// "Glemt passord": the email the reset link is sent to
/// </summary>
public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "E-postadresse er påkrevd.")]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;
}