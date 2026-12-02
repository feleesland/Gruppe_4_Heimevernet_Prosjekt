using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.ViewModels.Account;

/// <summary>
/// Registration form - Teacher: RegisterViewModel.cs. FirstName, LastName and PhoneNumber added
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/mvc/models/validation">Model validation in ASP.NET Core MVC</seealso>
public sealed class RegisterViewModel
{
    [Required]
    [StringLength(50)]
    [Display(Name = "Fornavn")]
    public string FirstName { get; init; } = string.Empty;

    [Required]
    [StringLength(50)]
    [Display(Name = "Etternavn")]
    public string LastName { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    [Display(Name = "E-post")]
    public string Email { get; init; } = string.Empty;

    [Required]
    [Phone]
    [Display(Name = "Telefonnummer")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Passord")]
    public string Password { get; init; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passordene matcher ikke.")]
    [Display(Name = "Gjenta passord")]
    public string ConfirmPassword { get; init; } = string.Empty;

}