using Heimevernet_Prosjekt.Models.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;
using System.Text.Encodings.Web;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Security.Authorization;

namespace Heimevernet_Prosjekt.Controllers;
/// <summary>
/// Provides authentication and account management actions, including sign-in, registration, sign-out, email
/// confirmation, and password recovery.
/// </summary>
/// <remarks>Supports local return URLs and protects account-changing POST requests against cross-site request
/// forgery.</remarks>
/// <param name="userManager">Manages application users and account-related operations.</param>
/// <param name="signInManager">Handles user authentication and sign-in state.</param>
/// <param name="emailSender">Sends account confirmation and password recovery messages.</param>
/// <remarks> Login, register, logout and password reset - Teacher: AccountController.cs
/// [ValidateAntiForgeryToken] on all POST methods - Docs: Prevent Cross-Site Request Forgery (XSRF/CSRF) attacks
/// https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
public sealed class AccountController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
    IEmailSender emailSender) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    /// <summary>
    /// Displays the access denied view.
    /// </summary>
    /// <returns>An action result that renders the access denied view.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    /// <summary>
    /// Authenticates a user and redirects to the requested local URL when successful.
    /// </summary>
    /// <param name="model">The login credentials and authentication options.</param>
    /// <returns>A view containing the login model when validation or authentication fails; otherwise, a redirect to the
    /// requested local URL.</returns>
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null)
        {
            var result = await signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);
            if (result.Succeeded)
            {
                return RedirectToLocalUrl(model.ReturnUrl);
            }
        }

        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        return View(model);
    }

    /// <summary>
    /// Signs out the current user and redirects to the login page.
    /// </summary>
    /// <returns>An action result that redirects to the login page.</returns>
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    /// <summary>
    /// Displays the registration form.
    /// </summary>
    /// <param name="returnUrl">The URL to redirect to after successful registration.</param>
    /// <returns>The registration view.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        // Back to the page they came from after confirming the email (e.g. "Ny ressurs" with the draft)
        ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        return View(new RegisterViewModel());
    }

    /// <summary>
    /// Registers a new user.
    /// </summary>
    /// <param name="model">The registration model.</param>
    /// <param name="returnUrl">The URL to redirect to after successful registration.</param>
    /// <returns>A view containing the registration model when validation fails; otherwise, a redirect to the requested local URL.</returns>
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        // Kept on the page if the form comes back with an error, and sent along in the email link
        ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // New user with name and phone; FirstName/LastName are our own fields on ApplicationUser, PhoneNumber is built into IdentityUser - Docs: Add, download, and delete custom user data
        // https://learn.microsoft.com/aspnet/core/security/authentication/add-user-data
        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            PhoneNumber = model.PhoneNumber,
            FirstName = model.FirstName,
            LastName = model.LastName,
            // Without email confirmation the account is ready right away (help with AI)
            EmailConfirmed = !userManager.Options.SignIn.RequireConfirmedAccount
        };
        var result = await userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            // New accounts always get the User role, never chosen by the user - Docs: Role-based authorization
            // https://learn.microsoft.com/aspnet/core/security/authorization/roles
            // Demo (Auth:AllowRoleChoice, on only for the expo): the visitor may try Operator. Admin can never be chosen,
            // and with the switch off the choice is ignored, so it can't be faked by editing the form (help with AI)
            // Docs: https://learn.microsoft.com/aspnet/core/fundamentals/configuration
            var allowRoleChoice = HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetValue("Auth:AllowRoleChoice", false);
            var role = allowRoleChoice && model.DemoRole == RoleNames.Operator ? RoleNames.Operator : RoleNames.User;
            await userManager.AddToRoleAsync(user, role);

            // Confirmation switched off (appsettings): log in now, no email is sent (help with AI)
            // Docs: https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm
            if (!userManager.Options.SignIn.RequireConfirmedAccount)
            {
                await signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Index", "Home");
            }

            // Send a link the user must click before they can log in - Docs: Account confirmation and password recovery
            // https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm
            var code = await userManager.GenerateEmailConfirmationTokenAsync(user);
            var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = Url.Action(
                nameof(ConfirmEmail),
                "Account",
                new { userId = user.Id, code = encodedCode, returnUrl = ViewData["ReturnUrl"] },
                Request.Scheme)
                ?? throw new InvalidOperationException("Could not generate the confirmation URL.");

            await emailSender.SendEmailAsync(
                model.Email,
                "Bekreft e-posten din",
                $"Bekreft kontoen din ved å <a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>klikke her</a>.");

            return RedirectToAction(nameof(RegisterConfirmation));
        }

        // Same result whether or not the email exists, so nobody can see who has an account (help with AI)
        var duplicateCodes = new[] { "DuplicateUserName", "DuplicateEmail" };
        var otherErrors = result.Errors.Where(e => !duplicateCodes.Contains(e.Code)).ToList();
        if (otherErrors.Count == 0)
        {               
            // Without email we can't send the warning, so say it here (help with AI)
            if (!userManager.Options.SignIn.RequireConfirmedAccount)
            {
                ModelState.AddModelError(string.Empty, "Det finnes allerede en konto med denne e-posten.");
                return View(model);
            }
            await emailSender.SendEmailAsync(
                model.Email,
                "Noen prøvde å registrere seg med e-posten din",
                "Det finnes allerede en konto med denne e-posten. Har du glemt passordet, kan du bruke «Glemt passord» på innloggingssiden.");
            return RedirectToAction(nameof(RegisterConfirmation));
        }

        // Other errors (e.g. password too short) don't reveal anything about other users
        foreach (var error in otherErrors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(model);
    }

    /// <summary>
    /// Displays the registration confirmation page.
    /// </summary>
    /// <returns>A view displaying the registration confirmation page.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult RegisterConfirmation()
    {
        return View();
    }

    /// <summary>
    /// The link in the email ends up here and confirms the account - Docs: Account confirmation and password recovery
    /// </summary>
    /// <param name="userId">The ID of the user whose email is to be confirmed.</param>
    /// <param name="code">The confirmation code.</param>
    /// <param name="returnUrl">The URL to redirect to after successful confirmation.</param>
    /// <returns>A view or a redirect result.</returns>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            return RedirectToAction("Index", "Home");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        // The link was already used (often the e-mail service opens it once to check it, then the user clicks): kult
        // the e-mail is confirmed, so go to login instead of showing an error (help with AI)
        if (user.EmailConfirmed)
        {
            TempData["Message"] = "E-posten din er allerede bekreftet. Du kan logge inn.";
            return RedirectToAction(nameof(Login), new { returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
        }

        IdentityResult result;
        try
        {
            var decodedCode = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            result = await userManager.ConfirmEmailAsync(user, decodedCode);
        }
        catch (FormatException)
        {
            result = IdentityResult.Failed();
        }

        // Confirmed: always to login with a message. From "Ny ressurs" (returnUrl), back to the draft after login
        if (result.Succeeded)
        {
            var fromDraft = Url.IsLocalUrl(returnUrl);
            TempData["Message"] = fromDraft
                ? "E-posten er bekreftet. Logg inn for å fortsette der du slapp."
                : "E-posten er bekreftet. Du kan logge inn nå.";
            return RedirectToAction(nameof(Login), new { returnUrl = fromDraft ? returnUrl : null });
        }

        return View();
    }

    /// <summary>
    /// Displays the forgot password form.
    /// </summary>
    /// <returns>The forgot password view.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    /// <summary>
    /// Displays the password reset form and sends a password reset email for a confirmed user account.
    /// </summary>
    /// <param name="model">The password reset request containing the user's email address.</param>
    /// <returns>An action result that redisplays the form when validation fails or redirects to the password reset confirmation
    /// page otherwise.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the password reset URL cannot be generated.</exception>
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && await userManager.IsEmailConfirmedAsync(user))
        {
            var code = await userManager.GeneratePasswordResetTokenAsync(user);
            var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { code = encodedCode, email = user.Email },
                Request.Scheme)
                ?? throw new InvalidOperationException("Could not generate the password reset URL.");

            await emailSender.SendEmailAsync(
                user.Email!,
                "Reset your password",
                $"Reset your password by <a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>clicking here</a>.");
        }

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }


    /// <summary>
    /// Displays the password reset confirmation page.
    /// </summary>
    /// <returns>The password reset confirmation view.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    /// <summary>
    /// Displays the password reset form.
    /// </summary>
    /// <param name="code">The password reset code.</param>
    /// <param name="email">The email address associated with the password reset request.</param>
    /// <returns>An action result containing the password reset form or a bad request response if the code or email address is
    /// missing.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult ResetPassword(string? code = null, string? email = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(email))
        {
            return BadRequest("A password reset code and email address are required.");
        }

        return View(new ResetPasswordViewModel { Code = code, Email = email });
    }


    /// <summary>
    /// Resets the user's password using the provided reset code.
    /// </summary>
    /// <param name="model">The password reset details, including the email address, reset code, and new password.</param>
    /// <returns>An action result that displays the reset form when validation fails, redirects to the confirmation page when the
    /// password is reset successfully or the user is not found, or redisplays the form with validation errors when the
    /// reset code or password is invalid.</returns>
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is null)
        {
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        string code;
        try
        {
            code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Code));
        }
        catch (FormatException)
        {
            ModelState.AddModelError(string.Empty, "The password reset code is invalid.");
            return View(model);
        }

        var result = await userManager.ResetPasswordAsync(user, code, model.Password);
        if (result.Succeeded)
        {
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(model);
    }


    /// <summary>
    /// Displays the password reset confirmation view.
    /// </summary>
    /// <returns>An action result that renders the password reset confirmation view.</returns>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult ResetPasswordConfirmation()
    {
        return View();
    }

    private IActionResult RedirectToLocalUrl(string? returnUrl)
    {
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Home")!;
    }
}