using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.ViewModels.Account;

/// <summary>
/// The form from the reset link in the email: the new password (twice) and the code from the link
/// </summary>
public sealed class ResetPasswordViewModel
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; init; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passordene matcher ikke.")]
    [Display(Name = "Bekreft passord")]
    public string ConfirmPassword { get; init; } = string.Empty;

    [Required]
    public string Code { get; init; } = string.Empty;
}