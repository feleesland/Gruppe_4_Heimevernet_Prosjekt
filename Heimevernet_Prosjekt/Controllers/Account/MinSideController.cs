using System.Text;
using System.Text.Encodings.Web;
using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Heimevernet_Prosjekt.Controllers;

/// <summary>
/// Provides authenticated actions for viewing and managing the current user's profile.
/// </summary>

[Authorize]
public class MinSideController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IResourceRepository _resourceRepository;
    private readonly IEmailSender _emailSender;

    /// <summary>
    /// Initializes a new instance of the MinSideController class.
    /// </summary>
    /// <param name="userManager">The user manager used to manage application users.</param>
    /// <param name="signInManager">The sign-in manager used to authenticate application users.</param>
    /// <param name="resourceRepository">The resource repository used to access resources.</param>
    /// <param name="emailSender">The email sender used to send email messages.</param>
    public MinSideController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IResourceRepository resourceRepository,
        IEmailSender emailSender)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _resourceRepository = resourceRepository;
        _emailSender = emailSender;
    }

    /// <summary>
    /// Displays the current user's profile and roles.
    /// </summary>
    /// <returns>A challenge response if no user is authenticated; otherwise, the profile view.</returns>
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        ViewData["Roles"] = string.Join(", ", await _userManager.GetRolesAsync(user));
        return View(user);
    }

    /// <summary>
    /// Displays the current user's profile information.
    /// </summary>
    /// <returns>An action result containing the profile view, or a challenge result if the user is not authenticated.</returns>
    public async Task<IActionResult> EditProfile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var model = new Models.ViewModels.Account.EditProfileViewModel
        {
            Phone = user.PhoneNumber,
            ActorKind = user.ActorKind,
            SelectedSkills = ActorTypes.Split(user.ActorSkills).ToList()
        };
        return View(model);
    }

    /// <summary>
    /// Updates the authenticated user's profile information.
    /// </summary>
    /// <remarks>Validation and identity update errors are displayed with the submitted model.</remarks>
    /// <param name="model">The profile information to update.</param>
    /// <returns>An action result that displays the profile view, challenges unauthenticated users, or redirects to the profile
    /// page after a successful update.</returns>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProfile(Models.ViewModels.Account.EditProfileViewModel model)
    {
        var isOperator = User.IsInRole(RoleNames.Operator);

        var actorError = ActorTypes.Validate(model.ActorKind, model.SelectedSkills, isOperator);
        if (actorError != null) ModelState.AddModelError(string.Empty, actorError);

        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        user.PhoneNumber = model.Phone;
        user.ActorKind = string.IsNullOrEmpty(model.ActorKind) ? null : model.ActorKind;
        user.ActorSkills = isOperator || model.SelectedSkills.Count == 0
            ? null
            : string.Join(";", model.SelectedSkills.Distinct());

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        TempData["Message"] = "Profilen din har blitt oppdatert.";
        return RedirectToAction("Index");
    }

    /// <summary>
    /// Sends a password reset link to the authenticated user's email address.
    /// </summary>
    /// <returns>A redirect to the index action after sending the reset link, or a challenge result if no user email address is
    /// available.</returns>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestPasswordReset()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user?.Email == null) return Challenge();

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = Url.Action("ResetPassword", "Account",
            new { code, email = user.Email }, Request.Scheme);

        await _emailSender.SendEmailAsync(user.Email, "Tilbakestill passord",
            $"Tilbakestill passordet ditt ved å <a href='{HtmlEncoder.Default.Encode(link!)}'>klikke her</a>.");

        TempData["Message"] = $"Vi har sendt en lenke til {user.Email}.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Displays the profile deletion page.
    /// </summary>
    /// <returns>A view result for the profile deletion page.</returns>
    [HttpGet]
    public IActionResult DeleteProfile() => View();

    /// <summary>
    /// Deletes the authenticated user's profile.
    /// </summary>
    /// <param name="password">The user's current password.</param>
    /// <returns>An action result that redirects to the home page after successful deletion, displays validation errors when
    /// deletion fails, or challenges unauthenticated users.</returns>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProfile(string? password)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        
        if (await _userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            ModelState.AddModelError(string.Empty,
                "Administratorer kan ikke slette seg selv. Be en annen administrator om å gjøre det.");
            return View();
        }

        if (string.IsNullOrEmpty(password) ||
            !await _userManager.CheckPasswordAsync(user, password))
        {
            ModelState.AddModelError(string.Empty, "Feil passord.");
            return View();
        }

        
        _resourceRepository.RemoveOwner(user.Id);

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View();
        }

        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

}